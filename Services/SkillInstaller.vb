Imports System.IO
Imports System.IO.Compression
Imports AgentSkillsManager.Models

Namespace Services
    Public Class SkillInstaller
        Public Sub InstallToDirectory(skill As SkillInfo, destinationRoot As String)
            If Not skill.IsValid Then Throw New InvalidOperationException("This skill did not pass validation.")
            If String.IsNullOrWhiteSpace(destinationRoot) Then Throw New ArgumentException("Choose a destination folder.")
            Directory.CreateDirectory(destinationRoot)

            Dim safeName = New String(skill.Name.Trim().Select(Function(c) If(Char.IsLetterOrDigit(c) OrElse c = "-"c OrElse c = "_"c, c, "-"c)).ToArray()).Trim("-"c).ToLowerInvariant()
            If String.IsNullOrWhiteSpace(safeName) Then safeName = "skill"
            Dim destination = Path.Combine(destinationRoot, safeName)
            If Directory.Exists(destination) Then
                Throw New IOException("A skill named '" & safeName & "' already exists at the destination. Remove it or choose another target.")
            End If

            Dim created As Boolean = False
            Try
                Directory.CreateDirectory(destination)
                created = True
                CopyDirectory(skill.FolderPath, destination)
            Catch
                If created Then
                    Try
                        Directory.Delete(destination, True)
                    Catch
                        ' Leave the partial copy in place if it cannot be removed.
                    End Try
                End If
                Throw
            End Try
        End Sub

        Public Function ExportChatGPTBundle(skill As SkillInfo, outputZip As String) As String
            If Not skill.IsValid Then Throw New InvalidOperationException("This skill did not pass validation.")
            Dim parent = Path.GetDirectoryName(outputZip)
            If Not String.IsNullOrWhiteSpace(parent) Then Directory.CreateDirectory(parent)
            If File.Exists(outputZip) Then File.Delete(outputZip)
            ZipFile.CreateFromDirectory(skill.FolderPath, outputZip, CompressionLevel.Optimal, False)
            Return outputZip
        End Function

        Private Sub CopyDirectory(source As String, destination As String)
            Directory.CreateDirectory(destination)
            For Each currentFile As String In System.IO.Directory.GetFiles(source)
                System.IO.File.Copy(currentFile, Path.Combine(destination, Path.GetFileName(currentFile)))
            Next
            For Each subDirectory As String In System.IO.Directory.GetDirectories(source)
                CopyDirectory(subDirectory, Path.Combine(destination, Path.GetFileName(subDirectory)))
            Next
        End Sub
    End Class
End Namespace

