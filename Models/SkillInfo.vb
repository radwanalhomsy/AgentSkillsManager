Namespace Models
    Public Class SkillInfo
        Public Property Name As String = ""
        Public Property Description As String = ""
        Public Property Category As String = "Uncategorized"
        Public Property FolderPath As String = ""
        Public Property SkillFilePath As String = ""
        Public Property Content As String = ""
        Public Property IsValid As Boolean
        Public Property ValidationMessage As String = ""
        Public Property SupportsChatGPT As Boolean
        Public Property SupportsOpenCode As Boolean
        Public Property SupportsBionic As Boolean
        Public Property InternetRequirement As InternetNeed = InternetNeed.NotDetected
        Public Property InternetHint As String = ""
    End Class
End Namespace
