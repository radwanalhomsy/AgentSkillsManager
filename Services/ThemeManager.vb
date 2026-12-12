Imports System.Drawing
Imports System.IO
Imports System.Security
Imports Microsoft.Win32

Namespace Services
    Public Enum AppTheme
        System
        Light
        Dark
    End Enum

    Public Class ThemePalette
        Public Property WindowBack As Color
        Public Property InputBack As Color
        Public Property Text As Color
        Public Property MutedText As Color
        Public Property Border As Color
        Public Property ButtonBack As Color
        Public Property ButtonHover As Color
        Public Property ButtonPressed As Color
        Public Property SelectionBack As Color
        Public Property SelectionText As Color
    End Class

    Public Class ThemeManager
        Private Const PersonalizeKey As String = "Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"

        Public Shared Function Resolve(mode As AppTheme) As AppTheme
            If mode <> AppTheme.System Then Return mode
            Return If(IsSystemDark(), AppTheme.Dark, AppTheme.Light)
        End Function

        Public Shared Function IsSystemDark() As Boolean
            Try
                Using key = Registry.CurrentUser.OpenSubKey(PersonalizeKey)
                    If key IsNot Nothing Then
                        Dim value = key.GetValue("AppsUseLightTheme")
                        If TypeOf value Is Integer Then Return CInt(value) = 0
                    End If
                End Using
            Catch ex As Exception When TypeOf ex Is UnauthorizedAccessException OrElse
                                       TypeOf ex Is SecurityException OrElse
                                       TypeOf ex Is IOException
                ' Fall back to the light palette when the preference cannot be read.
            End Try
            Return False
        End Function

        Public Shared Function CreatePalette(theme As AppTheme) As ThemePalette
            If theme = AppTheme.Dark Then
                Return New ThemePalette With {
                    .WindowBack = Color.FromArgb(31, 31, 31),
                    .InputBack = Color.FromArgb(45, 45, 48),
                    .Text = Color.FromArgb(241, 241, 241),
                    .MutedText = Color.FromArgb(170, 170, 170),
                    .Border = Color.FromArgb(63, 63, 70),
                    .ButtonBack = Color.FromArgb(51, 51, 55),
                    .ButtonHover = Color.FromArgb(62, 62, 66),
                    .ButtonPressed = Color.FromArgb(9, 71, 113),
                    .SelectionBack = Color.FromArgb(14, 99, 156),
                    .SelectionText = Color.White
                }
            End If

            Return New ThemePalette With {
                .WindowBack = Color.FromArgb(243, 243, 243),
                .InputBack = Color.White,
                .Text = Color.FromArgb(30, 30, 30),
                .MutedText = Color.FromArgb(96, 96, 96),
                .Border = Color.FromArgb(200, 200, 200),
                .ButtonBack = Color.FromArgb(250, 250, 250),
                .ButtonHover = Color.FromArgb(229, 241, 251),
                .ButtonPressed = Color.FromArgb(204, 228, 247),
                .SelectionBack = Color.FromArgb(0, 120, 215),
                .SelectionText = Color.White
            }
        End Function
    End Class
End Namespace
