Namespace Models
    Public Class DetectedAgent
        Public Property Id As String = ""
        Public Property Name As String = ""
        Public Property SkillsFolder As String = ""
        Public Property DetectionSource As String = ""
        Public Property SkillsFolderExists As Boolean
        Public Property Priority As Integer
    End Class

    Public Enum AgentTargetKind
        Agent
        Custom
        ChatGPT
    End Enum

    Public Class AgentTarget
        Public Property Kind As AgentTargetKind
        Public Property Id As String = ""
        Public Property DisplayName As String = ""
        Public Property SkillsFolder As String = ""
        Public Property DetectionSource As String = ""
        Public Property SkillsFolderExists As Boolean

        Public Overrides Function ToString() As String
            Return DisplayName
        End Function
    End Class

    Public Enum AgentScanRootKind
        AllDetected
        AgentFolder
        CustomFolder
    End Enum

    Public Class AgentScanRoot
        Public Property Kind As AgentScanRootKind
        Public Property AgentName As String = ""
        Public Property FolderPath As String = ""

        Public Overrides Function ToString() As String
            Select Case Kind
                Case AgentScanRootKind.AllDetected
                    Return AgentName
                Case AgentScanRootKind.CustomFolder
                    If String.IsNullOrWhiteSpace(FolderPath) Then Return "Custom folder..."
                    Return "Custom: " & FolderPath
                Case Else
                    Return AgentName & " - " & FolderPath
            End Select
        End Function
    End Class
End Namespace
