Imports System.IO
Imports System.Diagnostics
Imports System.Drawing
Imports System.Threading
Imports System.Threading.Tasks
Imports System.Windows.Forms
Imports Microsoft.Win32
Imports AgentSkillsManager.Models
Imports AgentSkillsManager.Services

Public Class MainForm
    Inherits Form

    Private ReadOnly scanner As New SkillScanner()
    Private ReadOnly installer As New SkillInstaller()
    Private ReadOnly detector As New AgentDetector()
    Private ReadOnly skills As New List(Of SkillInfo)()
    Private ReadOnly visibleSkills As New List(Of SkillInfo)()
    Private ReadOnly detectedAgents As New List(Of DetectedAgent)()
    Private ReadOnly skillList As New ListBox()
    Private ReadOnly preview As New RichTextBox()
    Private ReadOnly rootCombo As New ComboBox()
    Private ReadOnly targetBox As New TextBox()
    Private ReadOnly agentCombo As New ComboBox()
    Private ReadOnly statusLabel As New Label()
    Private ReadOnly compatibilityLabel As New Label()
    Private ReadOnly installButton As New Button()
    Private ReadOnly countLabel As New Label()
    Private ReadOnly searchBox As New TextBox()
    Private ReadOnly categoryCombo As New ComboBox()
    Private ReadOnly scanButton As New Button()
    Private ReadOnly browseButton As New Button()
    Private ReadOnly detectButton As New Button()
    Private ReadOnly scanProgress As New ProgressBar()
    Private ReadOnly themeButton As New Button()
    Private Const AllCategories As String = "All categories"
    Private suppressSelection As Boolean
    Private suppressRootSelection As Boolean
    Private suppressTargetSelection As Boolean
    Private scanning As Boolean
    Private detecting As Boolean
    Private userSelectedRoot As Boolean
    Private userSelectedTarget As Boolean
    Private isClosing As Boolean
    Private scanCts As CancellationTokenSource
    Private themeMode As AppTheme = AppTheme.System
    Private customTargetPath As String =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config", "opencode", "skills")

    Public Sub New()
        Text = "Agent Skills Manager"
        Width = 1180
        Height = 760
        MinimumSize = New Size(900, 600)
        StartPosition = FormStartPosition.CenterScreen
        BuildUi()
        AddHandler SystemEvents.UserPreferenceChanged, AddressOf SystemPreferenceChanged
        ApplyTheme()
    End Sub

    Private Sub BuildUi()
        Dim top As New Panel With {.Dock = DockStyle.Top, .Height = 126, .Padding = New Padding(12)}
        Dim row As New TableLayoutPanel With {.Dock = DockStyle.Top, .Height = 34, .ColumnCount = 6}
        row.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 120))
        row.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100))
        row.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 78))
        row.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 80))
        row.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 106))
        row.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 150))
        Dim rootLabel2 As New Label With {.Text = "Skills root folder:", .Dock = DockStyle.Fill, .TextAlign = ContentAlignment.MiddleLeft}
        rootCombo.Dock = DockStyle.Fill
        rootCombo.DropDownStyle = ComboBoxStyle.DropDownList
        AddHandler rootCombo.SelectedIndexChanged, AddressOf RootChoiceChanged
        browseButton.Text = "Browse..."
        browseButton.Dock = DockStyle.Fill
        AddHandler browseButton.Click, AddressOf BrowseRoot
        detectButton.Text = "Detect"
        detectButton.Dock = DockStyle.Fill
        AddHandler detectButton.Click, AddressOf DetectAgentsClick
        scanButton.Text = "Scan skills"
        scanButton.Dock = DockStyle.Fill
        AddHandler scanButton.Click, AddressOf ScanSkills
        themeButton.Text = "Theme: System"
        themeButton.Dock = DockStyle.Fill
        AddHandler themeButton.Click, AddressOf CycleTheme
        row.Controls.Add(rootLabel2, 0, 0)
        row.Controls.Add(rootCombo, 1, 0)
        row.Controls.Add(browseButton, 2, 0)
        row.Controls.Add(detectButton, 3, 0)
        row.Controls.Add(scanButton, 4, 0)
        row.Controls.Add(themeButton, 5, 0)

        Dim filterRow As New TableLayoutPanel With {.Dock = DockStyle.Top, .Height = 34, .ColumnCount = 4}
        filterRow.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 60))
        filterRow.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100))
        filterRow.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 80))
        filterRow.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 210))
        Dim searchLabel As New Label With {.Text = "Search:", .Dock = DockStyle.Fill, .TextAlign = ContentAlignment.MiddleLeft}
        searchBox.Dock = DockStyle.Fill
        AddHandler searchBox.TextChanged, AddressOf ApplyFilter
        Dim categoryLabel As New Label With {.Text = "Category:", .Dock = DockStyle.Fill, .TextAlign = ContentAlignment.MiddleLeft}
        categoryCombo.Dock = DockStyle.Fill
        categoryCombo.DropDownStyle = ComboBoxStyle.DropDownList
        AddHandler categoryCombo.SelectedIndexChanged, AddressOf ApplyFilter
        filterRow.Controls.Add(searchLabel, 0, 0)
        filterRow.Controls.Add(searchBox, 1, 0)
        filterRow.Controls.Add(categoryLabel, 2, 0)
        filterRow.Controls.Add(categoryCombo, 3, 0)
        countLabel.Dock = DockStyle.Top
        countLabel.Height = 24
        countLabel.Text = "Choose a folder and scan for SKILL.md files."
        scanProgress.Dock = DockStyle.Bottom
        scanProgress.Height = 8
        scanProgress.Style = ProgressBarStyle.Marquee
        scanProgress.MarqueeAnimationSpeed = 30
        scanProgress.Visible = False
        top.Controls.Add(scanProgress)
        top.Controls.Add(countLabel)
        top.Controls.Add(filterRow)
        top.Controls.Add(row)

        Dim split As New SplitContainer With {.Dock = DockStyle.Fill}
        Dim leftHeader As New Label With {.Text = "Found skills", .Dock = DockStyle.Top, .Height = 34, .Font = New Font(Font, FontStyle.Bold), .Padding = New Padding(10, 8, 0, 0)}
        skillList.Dock = DockStyle.Fill
        skillList.IntegralHeight = False
        AddHandler skillList.SelectedIndexChanged, AddressOf ShowSelectedSkill
        split.Panel1.Controls.Add(skillList)
        split.Panel1.Controls.Add(leftHeader)

        Dim right As New Panel With {.Dock = DockStyle.Fill, .Padding = New Padding(12)}
        Dim detailsHeader As New Label With {.Text = "Skill details / SKILL.md preview", .Dock = DockStyle.Top, .Height = 34, .Font = New Font(Font, FontStyle.Bold)}
        preview.Dock = DockStyle.Fill
        preview.ReadOnly = True
        preview.Font = New Font("Consolas", 10)
        preview.WordWrap = False
        Dim bottom As New TableLayoutPanel With {.Dock = DockStyle.Bottom, .Height = 166, .ColumnCount = 5, .RowCount = 3, .Padding = New Padding(0, 4, 0, 0)}
        bottom.ColumnStyles.Add(New ColumnStyle(SizeType.AutoSize))
        bottom.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 190))
        bottom.ColumnStyles.Add(New ColumnStyle(SizeType.AutoSize))
        bottom.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100))
        bottom.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 40))
        bottom.RowStyles.Add(New RowStyle(SizeType.Absolute, 60))
        bottom.RowStyles.Add(New RowStyle(SizeType.Absolute, 38))
        bottom.RowStyles.Add(New RowStyle(SizeType.Percent, 100))

        compatibilityLabel.Dock = DockStyle.Fill
        compatibilityLabel.TextAlign = ContentAlignment.MiddleLeft
        compatibilityLabel.AutoEllipsis = True
        compatibilityLabel.Text = "Compatibility will appear here."
        bottom.Controls.Add(compatibilityLabel, 0, 0)
        bottom.SetColumnSpan(compatibilityLabel, 5)

        Dim agentLabel As New Label With {.Text = "Install target:", .Dock = DockStyle.Fill, .TextAlign = ContentAlignment.MiddleLeft, .AutoSize = False}
        agentCombo.Dock = DockStyle.Fill
        agentCombo.Margin = New Padding(3, 4, 3, 4)
        agentCombo.DropDownStyle = ComboBoxStyle.DropDownList
        Dim targetLabel As New Label With {.Text = "Target folder:", .Dock = DockStyle.Fill, .TextAlign = ContentAlignment.MiddleLeft, .AutoSize = False}
        targetBox.Dock = DockStyle.Fill
        targetBox.Margin = New Padding(3, 4, 3, 4)
        AddHandler targetBox.TextChanged, AddressOf TargetTextChanged
        Dim targetBrowse As New Button With {.Text = "...", .Dock = DockStyle.Fill, .Margin = New Padding(3, 4, 0, 4)}
        AddHandler targetBrowse.Click, AddressOf BrowseTarget

        bottom.Controls.Add(agentLabel, 0, 1)
        bottom.Controls.Add(agentCombo, 1, 1)
        bottom.Controls.Add(targetLabel, 2, 1)
        bottom.Controls.Add(targetBox, 3, 1)
        bottom.Controls.Add(targetBrowse, 4, 1)

        installButton.Text = "Install selected skill"
        installButton.Dock = DockStyle.Fill
        installButton.Margin = New Padding(0, 4, 6, 4)
        installButton.Enabled = False
        AddHandler installButton.Click, AddressOf InstallSelected
        statusLabel.Dock = DockStyle.Fill
        statusLabel.TextAlign = ContentAlignment.MiddleLeft
        statusLabel.AutoEllipsis = True
        bottom.Controls.Add(installButton, 0, 2)
        bottom.SetColumnSpan(installButton, 2)
        bottom.Controls.Add(statusLabel, 2, 2)
        bottom.SetColumnSpan(statusLabel, 3)

        AddHandler agentCombo.SelectedIndexChanged, AddressOf AgentChanged
        PopulateInstallTargets()
        PopulateRootChoices()
        right.Controls.Add(preview)
        right.Controls.Add(bottom)
        right.Controls.Add(detailsHeader)
        split.Panel2.Controls.Add(right)

        Controls.Add(split)
        Controls.Add(top)
        AddHandler Me.FormClosing, AddressOf HandleFormClosing

        AddHandler Me.Shown, Async Sub(sender As Object, e As EventArgs)
                                        Dim desiredLeft As Integer = 340
                                        Dim minLeft As Integer = 240
                                        Dim minRight As Integer = 420
                                        If split.Width > (minLeft + minRight) Then
                                            split.Panel1MinSize = minLeft
                                            split.Panel2MinSize = minRight
                                            Dim maxAllowed As Integer = split.Width - split.Panel2MinSize
                                            If maxAllowed >= split.Panel1MinSize Then
                                                split.SplitterDistance = Math.Max(split.Panel1MinSize, Math.Min(desiredLeft, maxAllowed))
                                            End If
                                        End If
                                        Await DetectAgentsAsync(False)
                                    End Sub
    End Sub

    Private Sub PopulateCategoryFilter()
        Dim previous = TryCast(categoryCombo.SelectedItem, String)
        suppressSelection = True
        categoryCombo.BeginUpdate()
        Try
            categoryCombo.Items.Clear()
            categoryCombo.Items.Add(AllCategories)
            Dim categories = skills.
                Select(Function(s) s.Category).
                Where(Function(c) Not String.IsNullOrWhiteSpace(c)).
                Distinct(StringComparer.OrdinalIgnoreCase).
                OrderBy(Function(c) c, StringComparer.OrdinalIgnoreCase)
            For Each category In categories
                categoryCombo.Items.Add(category)
            Next
            Dim selectedIndex As Integer = 0
            If Not String.IsNullOrWhiteSpace(previous) Then
                Dim found = categoryCombo.FindStringExact(previous)
                If found >= 0 Then selectedIndex = found
            End If
            categoryCombo.SelectedIndex = selectedIndex
        Finally
            categoryCombo.EndUpdate()
            suppressSelection = False
        End Try
    End Sub

    Private Sub ApplyFilter(sender As Object, e As EventArgs)
        If suppressSelection Then Return

        Dim previous As SkillInfo = Nothing
        If skillList.SelectedIndex >= 0 AndAlso skillList.SelectedIndex < visibleSkills.Count Then
            previous = visibleSkills(skillList.SelectedIndex)
        End If

        Dim search = searchBox.Text.Trim()
        Dim category = TryCast(categoryCombo.SelectedItem, String)
        Dim filtered = skills.AsEnumerable()
        If Not String.IsNullOrWhiteSpace(search) Then
            filtered = filtered.Where(Function(s) ContainsText(s.Name, search) OrElse ContainsText(s.Description, search))
        End If
        If Not String.IsNullOrWhiteSpace(category) AndAlso
           Not String.Equals(category, AllCategories, StringComparison.OrdinalIgnoreCase) Then
            filtered = filtered.Where(Function(s) String.Equals(s.Category, category, StringComparison.OrdinalIgnoreCase))
        End If

        visibleSkills.Clear()
        visibleSkills.AddRange(filtered)

        suppressSelection = True
        Try
            skillList.BeginUpdate()
            skillList.Items.Clear()
            For Each item In visibleSkills
                Dim label = If(item.IsValid, item.Name, item.Name & "   (invalid)")
                Select Case item.InternetRequirement
                    Case InternetNeed.Required
                        label &= "   [internet]"
                    Case InternetNeed.Possible
                        label &= "   [internet?]"
                End Select
                skillList.Items.Add(label)
            Next
            skillList.EndUpdate()

            If previous IsNot Nothing Then
                Dim restored = visibleSkills.IndexOf(previous)
                If restored >= 0 Then skillList.SelectedIndex = restored
            End If
            If skillList.SelectedIndex < 0 AndAlso visibleSkills.Count > 0 Then
                skillList.SelectedIndex = 0
            End If
        Finally
            suppressSelection = False
        End Try

        UpdateCountLabel()
        If skillList.SelectedIndex < 0 Then
            preview.Clear()
            compatibilityLabel.Text = "Compatibility will appear here."
            installButton.Enabled = False
        Else
            ShowSelectedSkill(Nothing, EventArgs.Empty)
        End If
    End Sub

    Private Shared Function ContainsText(value As String, search As String) As Boolean
        Return Not String.IsNullOrEmpty(value) AndAlso
               value.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0
    End Function

    Private Sub UpdateCountLabel()
        If skills.Count = 0 Then
            countLabel.Text = "Choose a folder and scan for SKILL.md files."
            Return
        End If
        Dim validCount As Integer = skills.Where(Function(item) item.IsValid).Count()
        Dim internetCount As Integer = skills.Where(Function(item) item.InternetRequirement = InternetNeed.Required).Count()
        countLabel.Text = $"{visibleSkills.Count} of {skills.Count} skill(s) shown; {validCount} valid; {internetCount} require internet."
    End Sub

    Private Sub BrowseRoot(sender As Object, e As EventArgs)
        Using dialog As New FolderBrowserDialog()
            dialog.Description = "Select the folder containing skills and subfolders."
            Dim currentFolder = SelectedFolderPath()
            If Not String.IsNullOrWhiteSpace(currentFolder) AndAlso Directory.Exists(currentFolder) Then
                dialog.SelectedPath = currentFolder
            End If
            If dialog.ShowDialog(Me) = DialogResult.OK Then
                SetCustomRoot(dialog.SelectedPath)
            End If
        End Using
    End Sub

    Private Sub SetCustomRoot(path As String)
        If String.IsNullOrWhiteSpace(path) Then Return
        userSelectedRoot = True

        Dim existing = rootCombo.Items.OfType(Of AgentScanRoot)().
            FirstOrDefault(Function(item) item.Kind = AgentScanRootKind.CustomFolder)

        suppressRootSelection = True
        Try
            rootCombo.BeginUpdate()
            Dim index = If(existing Is Nothing, -1, rootCombo.Items.IndexOf(existing))
            If index >= 0 Then rootCombo.Items.RemoveAt(index)
            Dim custom = New AgentScanRoot With {
                .Kind = AgentScanRootKind.CustomFolder,
                .FolderPath = path
            }
            rootCombo.Items.Add(custom)
            rootCombo.SelectedItem = custom
        Finally
            rootCombo.EndUpdate()
            suppressRootSelection = False
        End Try

        statusLabel.Text = "Selected folder: " & path
    End Sub

    Private Sub RootChoiceChanged(sender As Object, e As EventArgs)
        If suppressRootSelection Then Return
        userSelectedRoot = True
        Dim choice = TryCast(rootCombo.SelectedItem, AgentScanRoot)
        If choice Is Nothing Then Return

        If choice.Kind = AgentScanRootKind.AgentFolder Then
            Dim agent = detectedAgents.FirstOrDefault(
                Function(item) String.Equals(item.SkillsFolder, choice.FolderPath, StringComparison.OrdinalIgnoreCase))
            If agent IsNot Nothing Then
                statusLabel.Text = $"{agent.Name} skills folder: {agent.SkillsFolder} ({agent.DetectionSource})"
                Return
            End If
        End If

        If choice.Kind = AgentScanRootKind.AllDetected Then
            statusLabel.Text = "Scanning will include all detected agent skills folders."
        End If
    End Sub

    Private Function SelectedFolderPath() As String
        Dim choice = TryCast(rootCombo.SelectedItem, AgentScanRoot)
        If choice Is Nothing Then Return ""
        Return If(choice.FolderPath, "")
    End Function

    Private Function SelectedScanRoots() As List(Of String)
        Dim paths As New List(Of String)()
        Dim choice = TryCast(rootCombo.SelectedItem, AgentScanRoot)
        If choice Is Nothing Then Return paths

        If choice.Kind = AgentScanRootKind.AllDetected Then
            For Each agent In detectedAgents
                If Not agent.SkillsFolderExists Then Continue For
                If Not paths.Contains(agent.SkillsFolder, StringComparer.OrdinalIgnoreCase) Then
                    paths.Add(agent.SkillsFolder)
                End If
            Next
        ElseIf Not String.IsNullOrWhiteSpace(choice.FolderPath) Then
            paths.Add(choice.FolderPath)
        End If

        Return paths
    End Function

    Private Sub PopulateRootChoices()
        Dim previous = TryCast(rootCombo.SelectedItem, AgentScanRoot)
        Dim previousPath = If(previous Is Nothing, "", If(previous.FolderPath, ""))
        Dim previousKind = If(previous Is Nothing, AgentScanRootKind.CustomFolder, previous.Kind)

        Dim folders As New List(Of DetectedAgent)()
        Dim seenFolders As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
        For Each agent In detectedAgents
            If Not agent.SkillsFolderExists Then Continue For
            If seenFolders.Add(agent.SkillsFolder) Then folders.Add(agent)
        Next

        suppressRootSelection = True
        Try
            rootCombo.BeginUpdate()
            rootCombo.Items.Clear()

            If folders.Count > 1 Then
                rootCombo.Items.Add(New AgentScanRoot With {
                    .Kind = AgentScanRootKind.AllDetected,
                    .AgentName = $"All detected agent folders ({folders.Count})"
                })
            End If

            For Each agent In folders
                rootCombo.Items.Add(New AgentScanRoot With {
                    .Kind = AgentScanRootKind.AgentFolder,
                    .AgentName = agent.Name,
                    .FolderPath = agent.SkillsFolder
                })
            Next

            Dim fallbackPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config", "opencode", "skills")
            Dim customPath = If(previousKind = AgentScanRootKind.CustomFolder AndAlso
                                Not String.IsNullOrWhiteSpace(previousPath),
                                previousPath,
                                fallbackPath)
            rootCombo.Items.Add(New AgentScanRoot With {
                .Kind = AgentScanRootKind.CustomFolder,
                .FolderPath = customPath
            })
        Finally
            rootCombo.EndUpdate()
            suppressRootSelection = False
        End Try

        Dim widestItem As Integer = 0
        For Each item In rootCombo.Items.OfType(Of AgentScanRoot)()
            widestItem = Math.Max(widestItem, TextRenderer.MeasureText(item.ToString(), rootCombo.Font).Width)
        Next
        If widestItem > 0 Then
            Dim screenWidth = If(Screen.PrimaryScreen IsNot Nothing, Screen.PrimaryScreen.Bounds.Width, 1920)
            rootCombo.DropDownWidth = Math.Max(rootCombo.Width,
                                               Math.Min(widestItem + 24, screenWidth - 80))
        End If

        Dim desired As AgentScanRoot = Nothing
        If previousKind = AgentScanRootKind.AllDetected Then
            desired = rootCombo.Items.OfType(Of AgentScanRoot)().
                FirstOrDefault(Function(item) item.Kind = AgentScanRootKind.AllDetected)
        ElseIf previousKind = AgentScanRootKind.AgentFolder AndAlso
               Not String.IsNullOrWhiteSpace(previousPath) Then
            desired = rootCombo.Items.OfType(Of AgentScanRoot)().
                FirstOrDefault(Function(item) item.Kind = AgentScanRootKind.AgentFolder AndAlso
                                             String.Equals(item.FolderPath, previousPath, StringComparison.OrdinalIgnoreCase))
        ElseIf previousKind = AgentScanRootKind.CustomFolder AndAlso
               Not String.IsNullOrWhiteSpace(previousPath) Then
            desired = rootCombo.Items.OfType(Of AgentScanRoot)().
                FirstOrDefault(Function(item) item.Kind = AgentScanRootKind.CustomFolder)
        End If

        If desired Is Nothing Then
            desired = rootCombo.Items.OfType(Of AgentScanRoot)().
                FirstOrDefault(Function(item) item.Kind <> AgentScanRootKind.CustomFolder)
        End If
        If desired Is Nothing Then
            desired = rootCombo.Items.OfType(Of AgentScanRoot)().
                FirstOrDefault(Function(item) item.Kind = AgentScanRootKind.CustomFolder)
        End If

        If Not userSelectedRoot Then
            Dim detectedChoice = rootCombo.Items.OfType(Of AgentScanRoot)().
                FirstOrDefault(Function(item) item.Kind <> AgentScanRootKind.CustomFolder)
            If detectedChoice IsNot Nothing Then desired = detectedChoice
        End If

        suppressRootSelection = True
        Try
            rootCombo.SelectedItem = desired
        Finally
            suppressRootSelection = False
        End Try
    End Sub

    Private Sub BrowseTarget(sender As Object, e As EventArgs)
        Using dialog As New FolderBrowserDialog()
            dialog.Description = "Select the agent's skills destination folder."
            Dim currentFolder = targetBox.Text.Trim()
            If Directory.Exists(currentFolder) Then dialog.SelectedPath = currentFolder
            If dialog.ShowDialog(Me) = DialogResult.OK Then
                SelectCustomTarget(dialog.SelectedPath)
            End If
        End Using
    End Sub

    Private Sub SelectCustomTarget(path As String)
        customTargetPath = path
        userSelectedTarget = True

        Dim custom = agentCombo.Items.OfType(Of AgentTarget)().
            FirstOrDefault(Function(target) target.Kind = AgentTargetKind.Custom)

        suppressTargetSelection = True
        Try
            If custom IsNot Nothing Then agentCombo.SelectedItem = custom
        Finally
            suppressTargetSelection = False
        End Try

        targetBox.Enabled = True
        targetBox.ReadOnly = False
        targetBox.Text = path
        statusLabel.Text = "Selected folder: " & path
    End Sub

    Private Sub TargetTextChanged(sender As Object, e As EventArgs)
        Dim target = TryCast(agentCombo.SelectedItem, AgentTarget)
        If target IsNot Nothing AndAlso target.Kind = AgentTargetKind.Custom Then
            customTargetPath = targetBox.Text
        End If
    End Sub

    Private Sub PopulateInstallTargets()
        Dim previous = TryCast(agentCombo.SelectedItem, AgentTarget)
        Dim previousKind = If(previous Is Nothing, AgentTargetKind.Custom, previous.Kind)
        Dim previousId = If(previous Is Nothing, "", previous.Id)

        suppressTargetSelection = True
        Try
            agentCombo.BeginUpdate()
            agentCombo.Items.Clear()

            For Each agent In detectedAgents
                agentCombo.Items.Add(New AgentTarget With {
                    .Kind = AgentTargetKind.Agent,
                    .Id = agent.Id,
                    .DisplayName = agent.Name,
                    .SkillsFolder = agent.SkillsFolder,
                    .DetectionSource = agent.DetectionSource,
                    .SkillsFolderExists = agent.SkillsFolderExists
                })
            Next

            agentCombo.Items.Add(New AgentTarget With {
                .Kind = AgentTargetKind.Custom,
                .DisplayName = "Custom folder..."
            })
            agentCombo.Items.Add(New AgentTarget With {
                .Kind = AgentTargetKind.ChatGPT,
                .DisplayName = "ChatGPT (export ZIP)"
            })
        Finally
            agentCombo.EndUpdate()
            suppressTargetSelection = False
        End Try

        Dim targets = agentCombo.Items.OfType(Of AgentTarget)().ToList()
        Dim desired As AgentTarget = Nothing

        If previousKind = AgentTargetKind.Agent AndAlso Not String.IsNullOrWhiteSpace(previousId) Then
            desired = targets.FirstOrDefault(
                Function(target) target.Kind = AgentTargetKind.Agent AndAlso target.Id = previousId)
        ElseIf previousKind = AgentTargetKind.ChatGPT Then
            desired = targets.FirstOrDefault(Function(target) target.Kind = AgentTargetKind.ChatGPT)
        Else
            desired = targets.FirstOrDefault(Function(target) target.Kind = AgentTargetKind.Custom)
        End If

        If Not userSelectedTarget AndAlso
           (desired Is Nothing OrElse desired.Kind <> AgentTargetKind.Agent) Then
            Dim firstAgent = targets.FirstOrDefault(
                Function(target) target.Kind = AgentTargetKind.Agent AndAlso target.SkillsFolderExists)
            If firstAgent IsNot Nothing Then desired = firstAgent
        End If

        If desired Is Nothing Then
            desired = targets.FirstOrDefault(Function(target) target.Kind = AgentTargetKind.Agent)
        End If
        If desired Is Nothing Then
            desired = targets.FirstOrDefault(Function(target) target.Kind = AgentTargetKind.Custom)
        End If

        suppressTargetSelection = True
        Try
            agentCombo.SelectedItem = desired
        Finally
            suppressTargetSelection = False
        End Try
        ApplySelectedInstallTarget()
    End Sub

    Private Sub ApplySelectedInstallTarget()
        Dim target = TryCast(agentCombo.SelectedItem, AgentTarget)
        If target Is Nothing Then
            targetBox.Text = ""
            targetBox.Enabled = False
            Return
        End If

        Select Case target.Kind
            Case AgentTargetKind.Agent
                targetBox.Enabled = True
                targetBox.ReadOnly = True
                targetBox.Text = target.SkillsFolder
                Dim suffix = If(target.SkillsFolderExists, "", " (folder will be created on install)")
                statusLabel.Text = $"{target.DisplayName}: {target.SkillsFolder}{suffix}"
            Case AgentTargetKind.Custom
                targetBox.Enabled = True
                targetBox.ReadOnly = False
                targetBox.Text = customTargetPath
                statusLabel.Text = "Choose the destination folder."
            Case Else
                targetBox.Text = ""
                targetBox.Enabled = False
                statusLabel.Text = "A ZIP bundle will be created for manual import in ChatGPT."
        End Select
    End Sub

    Private Async Sub DetectAgentsClick(sender As Object, e As EventArgs)
        If scanning OrElse detecting Then Return
        Await DetectAgentsAsync(True)
    End Sub

    Private Async Function DetectAgentsAsync(showErrors As Boolean) As Task
        If detecting Then Return

        detecting = True
        detectButton.Enabled = False
        detectButton.Text = "Detecting..."
        scanButton.Enabled = False
        countLabel.Text = "Detecting installed agent applications..."
        Dim previousStatus = statusLabel.Text

        Try
            Dim found = Await Task.Run(Function() detector.Detect())
            If isClosing Then Return

            detectedAgents.Clear()
            detectedAgents.AddRange(found)
            PopulateRootChoices()
            PopulateInstallTargets()

            Dim withSkillsFolder = found.Where(Function(agent) agent.SkillsFolderExists).Count()
            countLabel.Text = $"Detected {found.Count} installed agent(s); {withSkillsFolder} skills folder(s) available."
            If found.Count = 0 Then
                statusLabel.Text = "No installed agent applications detected. Use Browse to choose a skills folder."
            Else
                statusLabel.Text = "Detected: " & String.Join(", ", found.Select(Function(agent) agent.Name))
            End If
        Catch ex As Exception
            If Not isClosing Then
                countLabel.Text = "Agent detection failed. Use Browse to choose a skills folder."
                statusLabel.Text = previousStatus
                If showErrors Then
                    MessageBox.Show(ex.Message, "Agent detection failed", MessageBoxButtons.OK, MessageBoxIcon.Warning)
                End If
            End If
        Finally
            detecting = False
            If Not isClosing Then
                detectButton.Text = "Detect"
                detectButton.Enabled = Not scanning
                scanButton.Enabled = True
            End If
        End Try
    End Function

    Private Async Sub ScanSkills(sender As Object, e As EventArgs)
        If scanning Then
            scanButton.Enabled = False
            statusLabel.Text = "Cancelling scan..."
            If scanCts IsNot Nothing Then scanCts.Cancel()
            Return
        End If
        If detecting Then Return

        Dim roots = SelectedScanRoots()
        If roots.Count = 0 Then
            MessageBox.Show("Select an agent skills folder or browse for a folder first.", "Folder required", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Return
        End If

        Dim missingFolder = roots.FirstOrDefault(Function(path) Not Directory.Exists(path))
        If missingFolder IsNot Nothing Then
            MessageBox.Show("This folder does not exist:" & Environment.NewLine & missingFolder,
                            "Folder required", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Return
        End If

        scanning = True
        scanCts = New CancellationTokenSource()
        Dim token = scanCts.Token
        SetScanUiState(True)
        scanProgress.Visible = True
        statusLabel.Text = "Scanning..."
        countLabel.Text = If(roots.Count > 1,
                             $"Scanning {roots.Count} agent skills folders...",
                             "Scanning...")

        Dim progressReporter As New Progress(Of ScanProgress)(
            Sub(current)
                If isClosing OrElse Not scanning Then Return
                countLabel.Text = $"Scanning... {current.DirectoriesScanned:N0} folder(s) checked, {current.SkillsFound:N0} skill file(s) found."
            End Sub)

        Dim scanTimer = Stopwatch.StartNew()
        Try
            Dim results = Await Task.Run(Function() scanner.Scan(roots, progressReporter, token))
            If isClosing Then Return

            scanTimer.Stop()
            skills.Clear()
            skills.AddRange(results)
            PopulateCategoryFilter()
            ApplyFilter(Nothing, EventArgs.Empty)
            UpdateCountLabel()
            statusLabel.Text = If(roots.Count > 1,
                                  $"Scan completed in {scanTimer.Elapsed.TotalSeconds:0.0}s from {roots.Count} folders.",
                                  $"Scan completed in {scanTimer.Elapsed.TotalSeconds:0.0}s.")
            If visibleSkills.Count = 0 Then
                preview.Text = If(skills.Count = 0,
                                  "No SKILL.md files were found in the selected folder.",
                                  "No skills match the current search or category filter.")
            End If
        Catch ex As OperationCanceledException
            If Not isClosing Then
                statusLabel.Text = "Scan cancelled."
                If skills.Count = 0 Then
                    countLabel.Text = "Scan cancelled. Choose a folder and scan for SKILL.md files."
                Else
                    countLabel.Text = $"Scan cancelled; still showing {skills.Count:N0} previously loaded skill(s)."
                End If
            End If
        Catch ex As Exception
            If Not isClosing Then
                MessageBox.Show(ex.Message, "Scan failed", MessageBoxButtons.OK, MessageBoxIcon.Error)
                statusLabel.Text = "Scan failed."
                UpdateCountLabel()
            End If
        Finally
            scanning = False
            If Not isClosing Then
                scanProgress.Visible = False
                SetScanUiState(False)
            End If
            If scanCts IsNot Nothing Then
                scanCts.Dispose()
                scanCts = Nothing
            End If
        End Try
    End Sub

    Private Sub SetScanUiState(active As Boolean)
        rootCombo.Enabled = Not active
        browseButton.Enabled = Not active
        detectButton.Enabled = Not active AndAlso Not detecting
        scanButton.Enabled = True
        scanButton.Text = If(active, "Cancel scan", "Scan skills")

        If active Then
            installButton.Enabled = False
        Else
            Dim index = skillList.SelectedIndex
            installButton.Enabled = index >= 0 AndAlso index < visibleSkills.Count AndAlso visibleSkills(index).IsValid
        End If
    End Sub

    Private Sub HandleFormClosing(sender As Object, e As FormClosingEventArgs)
        isClosing = True
        RemoveHandler SystemEvents.UserPreferenceChanged, AddressOf SystemPreferenceChanged
        If scanCts IsNot Nothing Then
            Try
                scanCts.Cancel()
            Catch ex As ObjectDisposedException
                ' The scan already finished and disposed its token source.
            End Try
        End If
    End Sub

    Private Sub CycleTheme(sender As Object, e As EventArgs)
        Select Case themeMode
            Case AppTheme.System
                themeMode = AppTheme.Light
            Case AppTheme.Light
                themeMode = AppTheme.Dark
            Case Else
                themeMode = AppTheme.System
        End Select
        ApplyTheme()
    End Sub

    Private Sub SystemPreferenceChanged(sender As Object, e As UserPreferenceChangedEventArgs)
        If isClosing OrElse themeMode <> AppTheme.System Then Return
        If e.Category <> UserPreferenceCategory.General AndAlso
           e.Category <> UserPreferenceCategory.VisualStyle Then Return
        If Not IsHandleCreated OrElse IsDisposed Then Return

        If InvokeRequired Then
            BeginInvoke(New Action(AddressOf ApplyTheme))
        Else
            ApplyTheme()
        End If
    End Sub

    Private Sub ApplyTheme()
        If isClosing OrElse IsDisposed Then Return

        Dim resolved = ThemeManager.Resolve(themeMode)
        Dim colors = ThemeManager.CreatePalette(resolved)
        themeButton.Text = If(themeMode = AppTheme.System,
                              $"Theme: System ({resolved})",
                              $"Theme: {resolved}")
        ApplyThemeToControl(Me, colors)
    End Sub

    Private Sub ApplyThemeToControl(control As Control, colors As ThemePalette)
        Dim button = TryCast(control, Button)
        Dim textBoxControl = TryCast(control, TextBox)
        Dim richText = TryCast(control, RichTextBox)
        Dim listBoxControl = TryCast(control, ListBox)
        Dim comboBoxControl = TryCast(control, ComboBox)
        Dim labelControl = TryCast(control, Label)
        Dim splitControl = TryCast(control, SplitContainer)

        Select Case True
            Case button IsNot Nothing
                button.FlatStyle = FlatStyle.Flat
                button.UseVisualStyleBackColor = False
                button.BackColor = colors.ButtonBack
                button.ForeColor = colors.Text
                button.FlatAppearance.BorderSize = 1
                button.FlatAppearance.BorderColor = colors.Border
                button.FlatAppearance.MouseOverBackColor = colors.ButtonHover
                button.FlatAppearance.MouseDownBackColor = colors.ButtonPressed
            Case richText IsNot Nothing
                richText.BackColor = colors.InputBack
                richText.ForeColor = colors.Text
                richText.BorderStyle = BorderStyle.FixedSingle
            Case textBoxControl IsNot Nothing
                textBoxControl.BackColor = colors.InputBack
                textBoxControl.ForeColor = colors.Text
                textBoxControl.BorderStyle = BorderStyle.FixedSingle
            Case listBoxControl IsNot Nothing
                listBoxControl.BackColor = colors.InputBack
                listBoxControl.ForeColor = colors.Text
                listBoxControl.BorderStyle = BorderStyle.FixedSingle
            Case comboBoxControl IsNot Nothing
                comboBoxControl.FlatStyle = FlatStyle.Flat
                comboBoxControl.BackColor = colors.InputBack
                comboBoxControl.ForeColor = colors.Text
            Case labelControl IsNot Nothing
                labelControl.BackColor = Color.Transparent
                labelControl.ForeColor = colors.Text
            Case splitControl IsNot Nothing
                splitControl.BackColor = colors.Border
                splitControl.Panel1.BackColor = colors.WindowBack
                splitControl.Panel2.BackColor = colors.WindowBack
            Case TypeOf control Is ProgressBar
                ' The native progress bar keeps its system rendering.
            Case Else
                control.BackColor = colors.WindowBack
                control.ForeColor = colors.Text
        End Select

        For Each child As Control In control.Controls
            ApplyThemeToControl(child, colors)
        Next
    End Sub

    Private Sub ShowSelectedSkill(sender As Object, e As EventArgs)
        If suppressSelection Then Return
        Dim index = skillList.SelectedIndex
        If index < 0 OrElse index >= visibleSkills.Count Then
            preview.Clear()
            compatibilityLabel.Text = "Compatibility will appear here."
            installButton.Enabled = False
            Return
        End If
        Dim skill = visibleSkills(index)
        preview.Text = skill.Content
        compatibilityLabel.Text =
            $"Validation: {If(skill.IsValid, "VALID", "INVALID")}   |   ChatGPT: {Mark(skill.SupportsChatGPT)}   OpenCode: {Mark(skill.SupportsOpenCode)}   Bionic: {Mark(skill.SupportsBionic)}" &
            Environment.NewLine & FormatInternet(skill) &
            Environment.NewLine & skill.ValidationMessage
        installButton.Enabled = Not scanning AndAlso skill.IsValid
    End Sub

    Private Shared Function FormatInternet(skill As SkillInfo) As String
        Select Case skill.InternetRequirement
            Case InternetNeed.Required
                Return "Internet: required - " & skill.InternetHint & " Not suitable for local-only use."
            Case InternetNeed.Possible
                Return "Internet: possibly required - " & skill.InternetHint & " Verify before using with local models."
            Case Else
                Return "Internet: not detected - " & skill.InternetHint
        End Select
    End Function

    Private Function Mark(value As Boolean) As String
        Return If(value, "Yes", "No (see validation)")
    End Function

    Private Sub AgentChanged(sender As Object, e As EventArgs)
        If suppressTargetSelection Then Return
        userSelectedTarget = True
        ApplySelectedInstallTarget()
    End Sub

    Private Sub InstallSelected(sender As Object, e As EventArgs)
        Dim index = skillList.SelectedIndex
        If index < 0 OrElse index >= visibleSkills.Count Then Return
        Dim skill = visibleSkills(index)
        Dim target = TryCast(agentCombo.SelectedItem, AgentTarget)
        Try
            If target IsNot Nothing AndAlso target.Kind = AgentTargetKind.ChatGPT Then
                Using dialog As New SaveFileDialog()
                    dialog.Filter = "ZIP archive (*.zip)|*.zip"
                    dialog.FileName = skill.Name & ".zip"
                    If dialog.ShowDialog(Me) <> DialogResult.OK Then Return
                    Dim zipPath = installer.ExportChatGPTBundle(skill, dialog.FileName)
                    statusLabel.Text = "Exported: " & zipPath
                    MessageBox.Show("Skill bundle exported. Open ChatGPT -> Skills and use its upload/import option. This export does not install it automatically.", "Export complete", MessageBoxButtons.OK, MessageBoxIcon.Information)
                End Using
            Else
                If target IsNot Nothing AndAlso
                   target.Kind = AgentTargetKind.Agent AndAlso
                   Not String.IsNullOrWhiteSpace(target.SkillsFolder) Then
                    targetBox.Text = target.SkillsFolder
                End If

                If String.IsNullOrWhiteSpace(targetBox.Text) Then
                    MessageBox.Show("Choose the destination folder first.", "Destination required", MessageBoxButtons.OK, MessageBoxIcon.Information)
                    Return
                End If
                If MessageBox.Show($"Copy '{skill.Name}' and all supporting files to:{Environment.NewLine}{targetBox.Text}?",
                                   "Confirm installation", MessageBoxButtons.YesNo, MessageBoxIcon.Question) <> DialogResult.Yes Then Return
                installer.InstallToDirectory(skill, targetBox.Text)

                If target IsNot Nothing AndAlso target.Kind = AgentTargetKind.Agent Then
                    Dim detected = detectedAgents.FirstOrDefault(Function(agent) agent.Id = target.Id)
                    If detected IsNot Nothing Then
                        detected.SkillsFolderExists = Directory.Exists(detected.SkillsFolder)
                        If detected.SkillsFolderExists Then detected.DetectionSource = "skills folder found"
                    End If
                    PopulateRootChoices()
                    PopulateInstallTargets()
                End If

                statusLabel.Text = "Installed to " & targetBox.Text
                MessageBox.Show("Skill folder copied successfully. Restart or refresh the target agent if it does not appear immediately.", "Installation complete", MessageBoxButtons.OK, MessageBoxIcon.Information)
            End If
        Catch ex As Exception
            MessageBox.Show(ex.Message, "Installation failed", MessageBoxButtons.OK, MessageBoxIcon.Error)
            statusLabel.Text = "Installation failed."
        End Try
    End Sub
End Class
