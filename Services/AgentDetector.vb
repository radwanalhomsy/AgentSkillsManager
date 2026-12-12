Imports System.IO
Imports System.Text.RegularExpressions
Imports Microsoft.Win32
Imports AgentSkillsManager.Models

Namespace Services
    Public Class AgentDetector
        Public Function Detect() As List(Of DetectedAgent)
            Dim installedPrograms = ReadInstalledProgramNames()
            Dim extensions = ReadExtensionFolderNames()
            Dim results As New List(Of DetectedAgent)()

            For Each definition In BuildDefinitions()
                Dim skillsExists = Not String.IsNullOrWhiteSpace(definition.SkillsFolder) AndAlso
                                   Directory.Exists(definition.SkillsFolder)
                Dim evidence As String
                If skillsExists AndAlso definition.SkillsFolderCountsAsEvidence Then
                    evidence = "skills folder found"
                Else
                    evidence = FindDetectionEvidence(definition, installedPrograms, extensions)
                End If
                If String.IsNullOrWhiteSpace(evidence) Then Continue For

                results.Add(New DetectedAgent With {
                    .Id = definition.Id,
                    .Name = definition.Name,
                    .SkillsFolder = definition.SkillsFolder,
                    .SkillsFolderExists = skillsExists,
                    .DetectionSource = evidence,
                    .Priority = definition.Priority
                })
            Next

            Dim sharedFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".agents", "skills")
            If Directory.Exists(sharedFolder) AndAlso
               Not results.Any(Function(agent) SamePath(agent.SkillsFolder, sharedFolder)) Then
                results.Add(New DetectedAgent With {
                    .Id = "shared-agents",
                    .Name = "Shared agent skills",
                    .SkillsFolder = sharedFolder,
                    .SkillsFolderExists = True,
                    .DetectionSource = "shared ~/.agents skills folder found",
                    .Priority = 200
                })
            End If

            Return results.
                OrderBy(Function(agent) agent.Priority).
                ThenBy(Function(agent) agent.Name, StringComparer.OrdinalIgnoreCase).
                ToList()
        End Function

        Private Shared Function BuildDefinitions() As List(Of AgentDefinition)
            Dim home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
            Dim appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)
            Dim localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
            Dim programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)
            Dim programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)
            Dim config = Path.Combine(home, ".config")

            Dim definitions As New List(Of AgentDefinition)()

            definitions.Add(New AgentDefinition With {
                .Id = "claude-code",
                .Name = "Claude Code",
                .SkillsFolder = Path.Combine(home, ".claude", "skills"),
                .ConfigPaths = New String() {Path.Combine(home, ".claude")},
                .Commands = New String() {"claude"},
                .InstallPaths = New String() {
                    Path.Combine(localAppData, "Programs", "Claude"),
                    Path.Combine(localAppData, "AnthropicClaude")
                },
                .RegistryNames = New String() {"Claude Code", "Claude"},
                .Priority = 10
            })

            definitions.Add(New AgentDefinition With {
                .Id = "opencode",
                .Name = "OpenCode",
                .SkillsFolder = Path.Combine(config, "opencode", "skills"),
                .ConfigPaths = New String() {
                    Path.Combine(config, "opencode"),
                    Path.Combine(appData, "ai.opencode.desktop"),
                    Path.Combine(localAppData, "Programs", "ai.opencode.desktop")
                },
                .Commands = New String() {"opencode"},
                .InstallPaths = New String() {Path.Combine(localAppData, "Programs", "ai.opencode.desktop")},
                .RegistryNames = New String() {"OpenCode"},
                .Priority = 20
            })

            definitions.Add(New AgentDefinition With {
                .Id = "github-copilot",
                .Name = "GitHub Copilot",
                .SkillsFolder = Path.Combine(home, ".copilot", "skills"),
                .ConfigPaths = New String() {Path.Combine(home, ".copilot")},
                .Commands = New String() {"copilot"},
                .InstallPaths = New String() {
                    Path.Combine(localAppData, "Programs", "GitHub Copilot"),
                    Path.Combine(programFilesX86, "Microsoft", "Copilot")
                },
                .RegistryNames = New String() {"GitHub Copilot", "Copilot"},
                .Priority = 30
            })

            definitions.Add(New AgentDefinition With {
                .Id = "codex",
                .Name = "OpenAI Codex",
                .SkillsFolder = Path.Combine(home, ".codex", "skills"),
                .ConfigPaths = New String() {Path.Combine(home, ".codex")},
                .Commands = New String() {"codex"},
                .RegistryNames = New String() {"OpenAI Codex", "Codex"},
                .Priority = 40
            })

            definitions.Add(New AgentDefinition With {
                .Id = "gemini-cli",
                .Name = "Gemini CLI",
                .SkillsFolder = Path.Combine(home, ".gemini", "skills"),
                .ConfigPaths = New String() {Path.Combine(home, ".gemini")},
                .Commands = New String() {"gemini"},
                .RegistryNames = New String() {"Gemini CLI", "Gemini"},
                .Priority = 50
            })

            definitions.Add(New AgentDefinition With {
                .Id = "cursor",
                .Name = "Cursor",
                .SkillsFolder = Path.Combine(home, ".cursor", "skills"),
                .ConfigPaths = New String() {
                    Path.Combine(home, ".cursor"),
                    Path.Combine(appData, "Cursor")
                },
                .Commands = New String() {"cursor"},
                .InstallPaths = New String() {
                    Path.Combine(localAppData, "Programs", "cursor"),
                    Path.Combine(localAppData, "Programs", "Cursor")
                },
                .RegistryNames = New String() {"Cursor"},
                .Priority = 60
            })

            definitions.Add(New AgentDefinition With {
                .Id = "windsurf",
                .Name = "Windsurf",
                .SkillsFolder = Path.Combine(home, ".codeium", "windsurf", "skills"),
                .ConfigPaths = New String() {
                    Path.Combine(home, ".codeium", "windsurf"),
                    Path.Combine(appData, "Windsurf")
                },
                .Commands = New String() {"windsurf"},
                .InstallPaths = New String() {Path.Combine(localAppData, "Programs", "Windsurf")},
                .RegistryNames = New String() {"Windsurf"},
                .Priority = 70
            })

            definitions.Add(New AgentDefinition With {
                .Id = "lm-studio",
                .Name = "LM Studio (Bionic)",
                .SkillsFolder = Path.Combine(home, ".lmstudio", "skills"),
                .ConfigPaths = New String() {Path.Combine(home, ".lmstudio")},
                .Commands = New String() {"lms"},
                .InstallPaths = New String() {
                    Path.Combine(localAppData, "Programs", "LM Studio"),
                    Path.Combine(programFiles, "LM Studio")
                },
                .RegistryNames = New String() {"LM Studio", "Bionic"},
                .Priority = 80
            })

            definitions.Add(New AgentDefinition With {
                .Id = "cline",
                .Name = "Cline",
                .SkillsFolder = Path.Combine(home, ".agents", "skills"),
                .ConfigPaths = New String() {Path.Combine(home, ".cline")},
                .ExtensionPrefixes = New String() {"saoudrizwan.claude-dev-"},
                .RegistryNames = New String() {"Cline"},
                .SkillsFolderCountsAsEvidence = False,
                .Priority = 90
            })

            definitions.Add(New AgentDefinition With {
                .Id = "roo-code",
                .Name = "Roo Code",
                .SkillsFolder = Path.Combine(home, ".roo", "skills"),
                .ConfigPaths = New String() {Path.Combine(home, ".roo")},
                .ExtensionPrefixes = New String() {"rooveterinaryinc.roo-cline-", "roo-cline-"},
                .RegistryNames = New String() {"Roo Code", "Roo"},
                .Priority = 100
            })

            definitions.Add(New AgentDefinition With {
                .Id = "continue",
                .Name = "Continue",
                .SkillsFolder = Path.Combine(home, ".continue", "skills"),
                .ConfigPaths = New String() {Path.Combine(home, ".continue")},
                .Commands = New String() {"continue"},
                .ExtensionPrefixes = New String() {"continue.continue-"},
                .RegistryNames = New String() {"Continue"},
                .Priority = 110
            })

            definitions.Add(New AgentDefinition With {
                .Id = "goose",
                .Name = "Goose",
                .SkillsFolder = Path.Combine(config, "goose", "skills"),
                .ConfigPaths = New String() {Path.Combine(config, "goose")},
                .Commands = New String() {"goose"},
                .RegistryNames = New String() {"Goose"},
                .Priority = 120
            })

            definitions.Add(New AgentDefinition With {
                .Id = "amp",
                .Name = "Amp",
                .SkillsFolder = Path.Combine(config, "agents", "skills"),
                .ConfigPaths = New String() {
                    Path.Combine(config, "amp"),
                    Path.Combine(home, ".amp")
                },
                .Commands = New String() {"amp"},
                .RegistryNames = New String() {"Amp"},
                .Priority = 130
            })

            definitions.Add(New AgentDefinition With {
                .Id = "qoder",
                .Name = "Qoder",
                .SkillsFolder = Path.Combine(home, ".qoder", "skills"),
                .ConfigPaths = New String() {Path.Combine(home, ".qoder")},
                .Commands = New String() {"qoder"},
                .InstallPaths = New String() {Path.Combine(localAppData, "Programs", "Qoder")},
                .RegistryNames = New String() {"Qoder"},
                .Priority = 140
            })

            definitions.Add(New AgentDefinition With {
                .Id = "trae",
                .Name = "Trae",
                .SkillsFolder = Path.Combine(home, ".trae", "skills"),
                .ConfigPaths = New String() {Path.Combine(home, ".trae")},
                .Commands = New String() {"trae"},
                .InstallPaths = New String() {Path.Combine(localAppData, "Programs", "Trae")},
                .RegistryNames = New String() {"Trae"},
                .Priority = 150
            })

            definitions.Add(New AgentDefinition With {
                .Id = "kiro",
                .Name = "Kiro",
                .SkillsFolder = Path.Combine(home, ".kiro", "skills"),
                .ConfigPaths = New String() {Path.Combine(home, ".kiro")},
                .Commands = New String() {"kiro"},
                .InstallPaths = New String() {Path.Combine(localAppData, "Programs", "Kiro")},
                .RegistryNames = New String() {"Kiro"},
                .Priority = 160
            })

            definitions.Add(New AgentDefinition With {
                .Id = "antigravity",
                .Name = "Google Antigravity",
                .SkillsFolder = Path.Combine(home, ".gemini", "antigravity", "skills"),
                .ConfigPaths = New String() {Path.Combine(home, ".gemini", "antigravity")},
                .Commands = New String() {"antigravity"},
                .InstallPaths = New String() {Path.Combine(localAppData, "Programs", "Antigravity")},
                .RegistryNames = New String() {"Antigravity"},
                .Priority = 170
            })

            definitions.Add(New AgentDefinition With {
                .Id = "openclaw",
                .Name = "OpenClaw",
                .SkillsFolder = Path.Combine(home, ".openclaw", "skills"),
                .ConfigPaths = New String() {Path.Combine(home, ".openclaw")},
                .Commands = New String() {"openclaw"},
                .InstallPaths = New String() {Path.Combine(localAppData, "Programs", "OpenClaw")},
                .RegistryNames = New String() {"OpenClaw"},
                .Priority = 180
            })

            Return definitions
        End Function

        Private Shared Function FindDetectionEvidence(definition As AgentDefinition,
                                                      installedPrograms As List(Of String),
                                                      extensions As List(Of String)) As String
            For Each configPath In definition.ConfigPaths
                If Directory.Exists(configPath) Then Return "configuration folder found: " & configPath
            Next

            Dim extensionName = FindInstalledExtension(extensions, definition.ExtensionPrefixes)
            If Not String.IsNullOrWhiteSpace(extensionName) Then Return "extension found: " & extensionName

            For Each commandName In definition.Commands
                Dim commandPath = FindCommand(commandName)
                If Not String.IsNullOrWhiteSpace(commandPath) Then Return "command found: " & commandPath
            Next

            For Each installPath In definition.InstallPaths
                If Directory.Exists(installPath) Then Return "installed at " & installPath
            Next

            For Each programName In installedPrograms
                If MatchesAnyName(programName, definition.RegistryNames) Then
                    Return "installed program: " & programName
                End If
            Next

            Return ""
        End Function

        Private Shared Function MatchesAnyName(value As String, patterns As String()) As Boolean
            If patterns Is Nothing Then Return False
            For Each pattern In patterns
                If Regex.IsMatch(value, "\b" & Regex.Escape(pattern) & "\b", RegexOptions.IgnoreCase) Then
                    Return True
                End If
            Next
            Return False
        End Function

        Private Shared Function FindInstalledExtension(extensions As List(Of String),
                                                       prefixes As String()) As String
            If extensions Is Nothing OrElse prefixes Is Nothing Then Return ""
            For Each extensionName In extensions
                For Each prefix In prefixes
                    If extensionName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) Then
                        Return extensionName
                    End If
                Next
            Next
            Return ""
        End Function

        Private Shared Function ReadExtensionFolderNames() As List(Of String)
            Dim names As New List(Of String)()
            Dim home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
            Dim roots = New String() {
                Path.Combine(home, ".vscode", "extensions"),
                Path.Combine(home, ".vscode-insiders", "extensions"),
                Path.Combine(home, ".cursor", "extensions"),
                Path.Combine(home, ".windsurf", "extensions")
            }

            For Each root In roots
                If Not Directory.Exists(root) Then Continue For
                Try
                    For Each folder In Directory.GetDirectories(root)
                        names.Add(Path.GetFileName(folder))
                    Next
                Catch ex As Exception When TypeOf ex Is IOException OrElse
                                           TypeOf ex Is UnauthorizedAccessException
                    ' Ignore extension folders that cannot be read.
                End Try
            Next

            Return names
        End Function

        Private Shared Function FindCommand(command As String) As String
            Dim fileNames = New String() {
                command & ".exe", command & ".cmd", command & ".bat", command & ".ps1"
            }

            For Each folder In GetCommandFolders()
                For Each fileName In fileNames
                    Try
                        Dim candidate = Path.Combine(folder, fileName)
                        If File.Exists(candidate) Then Return candidate
                    Catch ex As ArgumentException
                        ' Ignore malformed PATH entries.
                    End Try
                Next
            Next

            Return ""
        End Function

        Private Shared Function GetCommandFolders() As List(Of String)
            Dim folders As New List(Of String)()
            Dim pathVariable = Environment.GetEnvironmentVariable("PATH")

            If Not String.IsNullOrWhiteSpace(pathVariable) Then
                For Each part In pathVariable.Split(Path.PathSeparator)
                    Dim folder = part.Trim().Trim(""""c)
                    If folder.Length > 0 AndAlso
                       Not folders.Contains(folder, StringComparer.OrdinalIgnoreCase) Then
                        folders.Add(folder)
                    End If
                Next
            End If

            Dim npmFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "npm")
            If Not folders.Contains(npmFolder, StringComparer.OrdinalIgnoreCase) Then
                folders.Add(npmFolder)
            End If

            Return folders
        End Function

        Private Shared Function ReadInstalledProgramNames() As List(Of String)
            Dim names As New List(Of String)()
            Dim uninstallPaths = New String() {
                "SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall",
                "SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"
            }

            For Each hive In {RegistryHive.LocalMachine, RegistryHive.CurrentUser}
                For Each view In {RegistryView.Registry64, RegistryView.Registry32}
                    For Each uninstallPath In uninstallPaths
                        Try
                            Using baseKey = RegistryKey.OpenBaseKey(hive, view)
                                Using uninstall = baseKey.OpenSubKey(uninstallPath)
                                    If uninstall Is Nothing Then Continue For

                                    For Each entryName In uninstall.GetSubKeyNames()
                                        Using entry = uninstall.OpenSubKey(entryName)
                                            If entry Is Nothing Then Continue For
                                            Dim displayName = TryCast(entry.GetValue("DisplayName"), String)
                                            If Not String.IsNullOrWhiteSpace(displayName) AndAlso
                                               Not names.Contains(displayName, StringComparer.OrdinalIgnoreCase) Then
                                                names.Add(displayName)
                                            End If
                                        End Using
                                    Next
                                End Using
                            End Using
                        Catch ex As Exception When TypeOf ex Is System.Security.SecurityException OrElse
                                                   TypeOf ex Is UnauthorizedAccessException OrElse
                                                   TypeOf ex Is IOException
                            ' Ignore registry keys that cannot be opened.
                        End Try
                    Next
                Next
            Next

            Return names
        End Function

        Private Shared Function SamePath(left As String, right As String) As Boolean
            If String.IsNullOrWhiteSpace(left) OrElse String.IsNullOrWhiteSpace(right) Then Return False
            Return String.Equals(Path.GetFullPath(left), Path.GetFullPath(right), StringComparison.OrdinalIgnoreCase)
        End Function

        Private Class AgentDefinition
            Public Property Id As String = ""
            Public Property Name As String = ""
            Public Property SkillsFolder As String = ""
            Public Property ConfigPaths As String() = Array.Empty(Of String)()
            Public Property Commands As String() = Array.Empty(Of String)()
            Public Property InstallPaths As String() = Array.Empty(Of String)()
            Public Property RegistryNames As String() = Array.Empty(Of String)()
            Public Property ExtensionPrefixes As String() = Array.Empty(Of String)()
            Public Property SkillsFolderCountsAsEvidence As Boolean = True
            Public Property Priority As Integer
        End Class
    End Class
End Namespace
