Imports System.IO
Imports System.Text
Imports System.Text.RegularExpressions
Imports System.Threading
Imports AgentSkillsManager.Models

Namespace Services
    Public Class SkillScanner
        Private Const ProgressReportFolderInterval As Integer = 16
        Private Const MaxAnalysisFiles As Integer = 40
        Private Const MaxAnalysisFileBytes As Long = 131072
        Private Const MaxAnalysisTotalBytes As Long = 2097152

        Private Shared ReadOnly StrongNetworkRegex As New Regex(
            "(?i)(\bcurl\b|\bwget\b|Invoke-WebRequest|Invoke-RestMethod|\brequests\.(get|post|put|patch|delete|head)\b|\burllib\b|http\.client|\bhttpx\b|\baiohttp\b|\baxios\b|\bfetch\s*\(|HttpClient|WebClient|XMLHttpRequest|api\.openai\.com|api\.anthropic\.com|generativelanguage\.googleapis\.com|huggingface\.co|api\.github\.com|Bearer\s+[A-Za-z0-9_\-\.]{8,}|[A-Z0-9_]*_API_KEY)",
            RegexOptions.Compiled)

        Private Shared ReadOnly WeakNetworkRegex As New Regex(
            "(?i)(internet|network access|web search|api key|remote server|download|online service|webhook|endpoint)",
            RegexOptions.Compiled)

        Private Shared ReadOnly NegatedNetworkRegex As New Regex(
            "(?i)((no|without)\s+(internet|network)|does\s+not\s+require\s+(an?\s+)?(internet|network)|doesn't\s+require\s+(an?\s+)?(internet|network))",
            RegexOptions.Compiled)

        Private Shared ReadOnly LocalEndpointRegex As New Regex(
            "(?i)(\blocalhost\b|127\.0\.0\.1|0\.0\.0\.0|\[::1\]|\bollama\b|lm\s*studio|llama\.cpp|local\s+model|local\s+llm)",
            RegexOptions.Compiled)

        Private Shared ReadOnly UrlRegex As New Regex(
            "(?i)https?://[^\s""'<>\)\]]+",
            RegexOptions.Compiled)

        Private Shared ReadOnly LocalHostUrlRegex As New Regex(
            "(?i)^https?://(localhost|127\.0\.0\.1|0\.0\.0\.0|\[::1\])(:\d+)?([/?#]|$)",
            RegexOptions.Compiled)

        Private Shared ReadOnly AnalyzableExtensions As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase) From {
            ".md", ".txt", ".py", ".js", ".mjs", ".cjs", ".ts", ".tsx", ".jsx",
            ".ps1", ".psm1", ".sh", ".bash", ".zsh", ".bat", ".cmd", ".rb", ".go",
            ".rs", ".java", ".kt", ".cs", ".php", ".pl", ".lua", ".json", ".yaml",
            ".yml", ".toml", ".ini", ".cfg", ".conf", ".env", ".sql", ".html", ".css"
        }

        Private Shared ReadOnly SkippedFolderNames As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase) From {
            ".git", ".vs", "node_modules", "bin", "obj", "dist", "build", "vendor", "__pycache__"
        }

        Public Function Scan(rootPath As String) As List(Of SkillInfo)
            Return Scan(rootPath, Nothing, CancellationToken.None)
        End Function

        Public Function Scan(rootPath As String, progress As IProgress(Of ScanProgress),
                             cancellationToken As CancellationToken) As List(Of SkillInfo)
            Return Scan(New String() {rootPath}, progress, cancellationToken)
        End Function

        Public Function Scan(rootPaths As IEnumerable(Of String), progress As IProgress(Of ScanProgress),
                             cancellationToken As CancellationToken) As List(Of SkillInfo)
            Dim results As New List(Of SkillInfo)()
            If rootPaths Is Nothing Then Return results

            Dim directoriesScanned As Integer = 0
            Dim seenSkillFiles As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)

            Dim onDirectoryVisited As Action =
                Sub()
                    directoriesScanned += 1
                    If progress IsNot Nothing AndAlso directoriesScanned Mod ProgressReportFolderInterval = 0 Then
                        ReportProgress(progress, directoriesScanned, results.Count)
                    End If
                End Sub

            For Each rootPath In rootPaths
                If String.IsNullOrWhiteSpace(rootPath) OrElse Not Directory.Exists(rootPath) Then Continue For

                For Each filePath In EnumerateSkillFiles(rootPath, cancellationToken, onDirectoryVisited)
                    cancellationToken.ThrowIfCancellationRequested()

                    Dim fullPath As String
                    Try
                        fullPath = Path.GetFullPath(filePath)
                    Catch ex As Exception When TypeOf ex Is ArgumentException OrElse
                                               TypeOf ex Is NotSupportedException OrElse
                                               TypeOf ex Is PathTooLongException
                        fullPath = filePath
                    End Try
                    If Not seenSkillFiles.Add(fullPath) Then Continue For

                    Try
                        Dim content = File.ReadAllText(filePath)
                        Dim skill = ParseSkill(rootPath, filePath, content)
                        results.Add(skill)
                        If progress IsNot Nothing Then
                            ReportProgress(progress, directoriesScanned, results.Count)
                        End If
                    Catch ex As OperationCanceledException
                        Throw
                    Catch ex As Exception
                        results.Add(New SkillInfo With {
                            .Name = Path.GetFileName(Path.GetDirectoryName(filePath)),
                            .FolderPath = Path.GetDirectoryName(filePath),
                            .SkillFilePath = filePath,
                            .Content = "Unable to read this skill: " & ex.Message,
                            .IsValid = False,
                            .ValidationMessage = ex.Message
                        })
                    End Try
                Next
            Next

            If progress IsNot Nothing Then
                ReportProgress(progress, directoriesScanned, results.Count)
            End If

            Return results.OrderBy(Function(s) s.Name).ToList()
        End Function

        Private Shared Sub ReportProgress(progress As IProgress(Of ScanProgress),
                                          directoriesScanned As Integer, skillsFound As Integer)
            progress.Report(New ScanProgress With {
                .DirectoriesScanned = directoriesScanned,
                .SkillsFound = skillsFound
            })
        End Sub

        Private Iterator Function EnumerateSkillFiles(rootPath As String,
                                                      cancellationToken As CancellationToken,
                                                      onDirectoryVisited As Action) As IEnumerable(Of String)
            Dim pending As New Stack(Of String)()
            pending.Push(rootPath)

            While pending.Count > 0
                cancellationToken.ThrowIfCancellationRequested()
                Dim current = pending.Pop()
                onDirectoryVisited?.Invoke()

                Dim files() As String = Array.Empty(Of String)()
                Dim folders() As String = Array.Empty(Of String)()

                Try
                    files = Directory.GetFiles(current)
                    folders = Directory.GetDirectories(current)
                Catch ex As Exception When TypeOf ex Is UnauthorizedAccessException OrElse
                                           TypeOf ex Is IOException
                    Continue While
                End Try

                For Each file In files
                    cancellationToken.ThrowIfCancellationRequested()
                    If String.Equals(Path.GetFileName(file), "SKILL.md", StringComparison.Ordinal) Then
                        Yield file
                    End If
                Next

                For Each folder In folders
                    cancellationToken.ThrowIfCancellationRequested()
                    Try
                        If (File.GetAttributes(folder) And FileAttributes.ReparsePoint) = 0 Then
                            pending.Push(folder)
                        End If
                    Catch ex As Exception When TypeOf ex Is UnauthorizedAccessException OrElse
                                               TypeOf ex Is IOException
                        ' Skip folders that cannot be inspected.
                    End Try
                Next
            End While
        End Function

        Private Function ParseSkill(rootPath As String, filePath As String, content As String) As SkillInfo
            Dim folder = Path.GetDirectoryName(filePath)
            Dim frontmatter = ""
            Dim body = content
            Dim match = Regex.Match(content, "\A\s*---\s*\r?\n(?<meta>.*?)\r?\n---\s*(?<body>[\s\S]*)\z",
                                    RegexOptions.Singleline)
            If match.Success Then
                frontmatter = match.Groups("meta").Value
                body = match.Groups("body").Value
            End If

            Dim name = ReadYamlScalar(frontmatter, "name").Trim()
            Dim description = ReadYamlScalar(frontmatter, "description").Trim()
            Dim category = GetCategory(rootPath, folder, frontmatter)
            Dim internet = AssessInternet(frontmatter, folder, content)
            Dim messages As New List(Of String)()

            If Not match.Success Then messages.Add("Missing YAML frontmatter (--- ... ---).")
            If String.IsNullOrWhiteSpace(name) Then messages.Add("Missing required 'name' field.")
            If String.IsNullOrWhiteSpace(description) Then messages.Add("Missing required 'description' field.")
            If description.Length > 1024 Then messages.Add("'description' exceeds 1024 characters.")
            If name.Length > 64 Then messages.Add("'name' exceeds 64 characters.")
            If name <> "" AndAlso Not Regex.IsMatch(name, "^[a-z0-9]+(-[a-z0-9]+)*$") Then
                messages.Add("'name' should use lowercase letters, numbers, and hyphens.")
            End If
            If String.IsNullOrWhiteSpace(body) Then messages.Add("Skill instructions are empty.")

            Dim valid = messages.Count = 0
            Return New SkillInfo With {
                .Name = If(String.IsNullOrWhiteSpace(name), Path.GetFileName(folder), name),
                .Description = If(String.IsNullOrWhiteSpace(description), "", description),
                .Category = category,
                .FolderPath = folder,
                .SkillFilePath = filePath,
                .Content = content,
                .IsValid = valid,
                .ValidationMessage = If(valid, "Valid Agent Skills format.", String.Join(Environment.NewLine, messages)),
                .SupportsChatGPT = valid,
                .SupportsOpenCode = valid,
                .SupportsBionic = valid,
                .InternetRequirement = internet.Need,
                .InternetHint = internet.Hint
            }
        End Function

        Private Function AssessInternet(frontmatter As String, folder As String, content As String) As InternetAssessment
            Dim declared = ReadExplicitInternetNeed(frontmatter)
            If declared.HasValue Then
                If declared.Value = InternetNeed.Required Then
                    Return New InternetAssessment With {
                        .Need = InternetNeed.Required,
                        .Hint = "Declared as requiring internet in frontmatter."
                    }
                End If
                Return New InternetAssessment With {
                    .Need = InternetNeed.NotDetected,
                    .Hint = "Declared as local/offline in frontmatter."
                }
            End If

            Dim analysisText = CollectNetworkAnalysisText(folder, content)

            Dim strongMatches = StrongNetworkRegex.Matches(analysisText)
            If strongMatches.Count > 0 Then
                Return New InternetAssessment With {
                    .Need = InternetNeed.Required,
                    .Hint = "Network/API usage detected: " & SummarizeMatches(strongMatches) & "."
                }
            End If

            Dim remoteUrls = FindRemoteUrls(analysisText)
            If remoteUrls.Count > 0 Then
                Return New InternetAssessment With {
                    .Need = InternetNeed.Possible,
                    .Hint = "Remote URL(s) found: " & String.Join(", ", remoteUrls) & ". Check whether scripts call them."
                }
            End If

            If WeakNetworkRegex.IsMatch(analysisText) AndAlso
               Not NegatedNetworkRegex.IsMatch(analysisText) Then
                Return New InternetAssessment With {
                    .Need = InternetNeed.Possible,
                    .Hint = "Mentions internet/network access; check the instructions and supporting scripts."
                }
            End If

            If LocalEndpointRegex.IsMatch(analysisText) Then
                Return New InternetAssessment With {
                    .Need = InternetNeed.NotDetected,
                    .Hint = "References local endpoints or local models (localhost/Ollama/LM Studio)."
                }
            End If

            Return New InternetAssessment With {
                .Need = InternetNeed.NotDetected,
                .Hint = "No network usage patterns found; likely works with local models."
            }
        End Function

        Private Function ReadExplicitInternetNeed(frontmatter As String) As InternetNeed?
            If String.IsNullOrWhiteSpace(frontmatter) Then Return Nothing

            Dim keys = {
                "requires_internet", "requires-internet",
                "requires_network", "requires-network",
                "needs_internet", "needs-internet",
                "internet_required", "internet-required",
                "internet", "network"
            }
            Dim flattened = Regex.Replace(frontmatter, "(?m)^[ \t]+", "")

            For Each key In keys
                Dim value = ReadYamlScalar(flattened, key).Trim().ToLowerInvariant()
                If value = "" Then Continue For
                Select Case value
                    Case "true", "yes", "required", "online", "remote", "internet"
                        Return InternetNeed.Required
                    Case "false", "no", "none", "offline", "local", "local-only", "local_only", "localonly"
                        Return InternetNeed.NotDetected
                End Select
            Next

            Return Nothing
        End Function

        Private Function CollectNetworkAnalysisText(folder As String, content As String) As String
            Dim builder As New StringBuilder(content)
            Dim filesRead As Integer = 0
            Dim bytesRead As Long = 0

            Try
                For Each analysisFile In EnumerateAnalysisFiles(folder)
                    If filesRead >= MaxAnalysisFiles OrElse bytesRead >= MaxAnalysisTotalBytes Then Exit For
                    If Not AnalyzableExtensions.Contains(Path.GetExtension(analysisFile)) Then Continue For

                    Try
                        Dim info As New FileInfo(analysisFile)
                        If info.Length = 0 OrElse info.Length > MaxAnalysisFileBytes Then Continue For
                        If bytesRead + info.Length > MaxAnalysisTotalBytes Then Exit For
                        builder.AppendLine().AppendLine(File.ReadAllText(analysisFile))
                        filesRead += 1
                        bytesRead += info.Length
                    Catch ex As Exception When TypeOf ex Is IOException OrElse
                                               TypeOf ex Is UnauthorizedAccessException
                        ' Skip files that cannot be read.
                    End Try
                Next
            Catch ex As Exception When TypeOf ex Is IOException OrElse
                                       TypeOf ex Is UnauthorizedAccessException
                ' Keep the SKILL.md analysis even if a subfolder cannot be read.
            End Try

            Return builder.ToString()
        End Function

        Private Iterator Function EnumerateAnalysisFiles(rootPath As String) As IEnumerable(Of String)
            Dim pending As New Stack(Of String)()
            pending.Push(rootPath)

            While pending.Count > 0
                Dim current = pending.Pop()
                Dim files() As String = Array.Empty(Of String)()
                Dim folders() As String = Array.Empty(Of String)()

                Try
                    files = Directory.GetFiles(current)
                    folders = Directory.GetDirectories(current)
                Catch ex As Exception When TypeOf ex Is UnauthorizedAccessException OrElse
                                           TypeOf ex Is IOException
                    Continue While
                End Try

                For Each analysisFile In files
                    Yield analysisFile
                Next

                For Each folder In folders
                    If SkippedFolderNames.Contains(Path.GetFileName(folder)) Then Continue For
                    Try
                        If (File.GetAttributes(folder) And FileAttributes.ReparsePoint) = 0 Then
                            pending.Push(folder)
                        End If
                    Catch ex As Exception When TypeOf ex Is UnauthorizedAccessException OrElse
                                               TypeOf ex Is IOException
                        ' Skip folders that cannot be inspected.
                    End Try
                Next
            End While
        End Function

        Private Shared Function FindRemoteUrls(text As String) As List(Of String)
            Dim urls As New List(Of String)()

            For Each match As Match In UrlRegex.Matches(text)
                Dim url = match.Value.TrimEnd("."c, ","c, ";"c)
                If LocalHostUrlRegex.IsMatch(url) Then Continue For
                If urls.Contains(url, StringComparer.OrdinalIgnoreCase) Then Continue For

                If url.Length > 80 Then url = url.Substring(0, 77) & "..."
                urls.Add(url)
                If urls.Count >= 3 Then Exit For
            Next

            Return urls
        End Function

        Private Shared Function SummarizeMatches(matches As MatchCollection) As String
            Dim values As New List(Of String)()

            For Each match As Match In matches
                Dim value = match.Value.Trim()
                If value.Length > 40 Then value = value.Substring(0, 37) & "..."
                If values.Contains(value, StringComparer.OrdinalIgnoreCase) Then Continue For

                values.Add(value)
                If values.Count >= 3 Then Exit For
            Next

            Return String.Join(", ", values)
        End Function

        Private Class InternetAssessment
            Public Property Need As InternetNeed
            Public Property Hint As String = ""
        End Class

        Private Function GetCategory(rootPath As String, folder As String, frontmatter As String) As String
            Dim direct = ReadYamlScalar(frontmatter, "category").Trim()
            If Not String.IsNullOrWhiteSpace(direct) Then Return direct

            Dim metaMatch = Regex.Match(frontmatter, "(?ms)^metadata:\s*\r?\n(?<meta>(?:[ \t]+.*\r?\n?)*)")
            If metaMatch.Success Then
                Dim nested = ReadYamlScalar(metaMatch.Groups("meta").Value, "category").Trim()
                If Not String.IsNullOrWhiteSpace(nested) Then Return nested
            End If

            Dim relative = Path.GetRelativePath(rootPath, folder)
            Dim parts = relative.Split(New Char() {Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar}, StringSplitOptions.RemoveEmptyEntries)
            If parts.Length > 1 Then Return parts(0)
            Return "Uncategorized"
        End Function

        Private Function ReadYamlScalar(frontmatter As String, key As String) As String
            If String.IsNullOrWhiteSpace(frontmatter) Then Return ""
            Dim m = Regex.Match(frontmatter, "(?m)^" & Regex.Escape(key) & "\s*:\s*(?<value>.*)$")
            If Not m.Success Then Return ""
            Dim value = m.Groups("value").Value.Trim()
            If value.Length >= 2 AndAlso
               ((value(0) = ChrW(34) AndAlso value(value.Length - 1) = ChrW(34)) OrElse
                (value(0) = "'"c AndAlso value(value.Length - 1) = "'"c)) Then
                value = value.Substring(1, value.Length - 2)
            End If
            Return value
        End Function
    End Class
End Namespace

