Imports System
Imports System.Collections.Generic
Imports System.Drawing
Imports System.IO
Imports System.Runtime.InteropServices
Imports System.Windows.Forms

' 無料版画面: カウンター2個まで、グローバルホットキー、OBS用txt出力、プリセットJSON。
' 外部送信なし。すべてローカル処理。
Public Class MainFormBase
    Inherits Form

    Protected Overridable ReadOnly Property IsPro As Boolean
        Get
            Return False
        End Get
    End Property

    Protected _set As New CounterSet()
    Protected ReadOnly _history As New List(Of HistoryEntry)()
    Protected _selectedIndex As Integer = -1
    Private _loading As Boolean
    Private _demoMode As Boolean

    Private ReadOnly _list As New ListView()
    Private ReadOnly _status As New Label()
    Private ReadOnly _nameBox As New TextBox()
    Private ReadOnly _valueBox As New NumericUpDown()
    Private ReadOnly _goalBox As New NumericUpDown()
    Private ReadOnly _stepBox As New NumericUpDown()
    Private ReadOnly _hotkeyUpBox As New TextBox()
    Private ReadOnly _hotkeyDownBox As New TextBox()
    Private ReadOnly _hotkeyResetBox As New TextBox()
    Private ReadOnly _templateBox As New TextBox()
    Private ReadOnly _outputBox As New TextBox()
    Private ReadOnly _previewBox As New TextBox()
    Private ReadOnly _historyBox As New ListBox()
    Private ReadOnly _addButton As New Button()
    Private ReadOnly _deleteButton As New Button()

    ' ホットキー登録: id -> (カウンター番号, 操作)
    Private ReadOnly _hotkeyMap As New Dictionary(Of Integer, Tuple(Of Integer, String))()
    Private _nextHotkeyId As Integer = 1

    <DllImport("user32.dll", SetLastError:=True)>
    Private Shared Function RegisterHotKey(hWnd As IntPtr, id As Integer, fsModifiers As UInteger, vk As UInteger) As Boolean
    End Function

    <DllImport("user32.dll", SetLastError:=True)>
    Private Shared Function UnregisterHotKey(hWnd As IntPtr, id As Integer) As Boolean
    End Function

    Public Sub New()
        Text = "周回・死亡カウンター工房(無料版)"
        Width = 1120
        Height = 880
        MinimumSize = New Size(920, 620)
        StartPosition = FormStartPosition.CenterScreen
        Font = New Font("Yu Gothic UI", 9.5F)

        Dim note As New Label With {
            .Text = "ゲーム配信の死亡回数・周回数・勝敗などを数えます。ホットキーはゲーム中でも効きます。" &
                    "txt出力はOBSのテキストソース(ファイルから読み取り)でそのまま使えます。外部送信は行いません。",
            .Dock = DockStyle.Top, .Height = 28, .Padding = New Padding(8, 6, 8, 0)}

        Dim toolbar As New FlowLayoutPanel With {.Dock = DockStyle.Top, .AutoSize = True, .AutoSizeMode = AutoSizeMode.GrowAndShrink, .Padding = New Padding(6)}
        _addButton.Text = "カウンター追加"
        _addButton.Width = 130 : _addButton.Height = 30
        AddHandler _addButton.Click, Sub(s, e) AddCounter()
        _deleteButton.Text = "選択を削除"
        _deleteButton.Width = 110 : _deleteButton.Height = 30
        AddHandler _deleteButton.Click, Sub(s, e) DeleteCounter()
        Dim saveButton As New Button With {.Text = "プリセット保存(JSON)", .Width = 170, .Height = 30}
        AddHandler saveButton.Click, Sub(s, e) SavePresetDialog()
        Dim loadButton As New Button With {.Text = "プリセット読込(JSON)", .Width = 170, .Height = 30}
        AddHandler loadButton.Click, Sub(s, e) LoadPresetDialog()
        Dim folderButton As New Button With {.Text = "txt出力先を選ぶ", .Width = 140, .Height = 30}
        AddHandler folderButton.Click, Sub(s, e) ChooseOutputFolder()
        Dim writeButton As New Button With {.Text = "txt今すぐ出力", .Width = 130, .Height = 30}
        AddHandler writeButton.Click, Sub(s, e) WriteTxt(True)
        toolbar.Controls.AddRange({_addButton, _deleteButton, saveButton, loadButton, folderButton, writeButton})
        AddProToolbarButtons(toolbar)

        _status.Dock = DockStyle.Bottom
        _status.Height = 28
        _status.Padding = New Padding(8, 5, 8, 0)
        _status.Text = "カウンターを追加するか、プリセットを読み込んでください。"

        Dim split As New SplitContainer With {.Dock = DockStyle.Fill, .Orientation = Orientation.Vertical}
        Dim leftPanel As New Panel With {.Dock = DockStyle.Fill}
        Dim leftLabel As New Label With {.Text = "カウンター一覧(クリックで選択)", .Dock = DockStyle.Top, .Height = 24, .Padding = New Padding(6, 4, 0, 0)}
        _list.Dock = DockStyle.Fill
        _list.View = View.Details
        _list.FullRowSelect = True
        _list.MultiSelect = False
        _list.Columns.Add("名前", 150)
        _list.Columns.Add("現在値", 80)
        _list.Columns.Add("目標", 80)
        _list.Columns.Add("状態", 90)
        AddHandler _list.SelectedIndexChanged, Sub(s, e)
                                                   If _list.SelectedIndices.Count > 0 Then
                                                       _selectedIndex = _list.SelectedIndices(0)
                                                       LoadEditor()
                                                   End If
                                               End Sub
        leftPanel.Controls.Add(_list)
        leftPanel.Controls.Add(leftLabel)
        split.Panel1.Controls.Add(leftPanel)

        Dim rightPanel As New Panel With {.Dock = DockStyle.Fill, .AutoScroll = True, .Padding = New Padding(8)}
        Dim layout As New TableLayoutPanel With {.Dock = DockStyle.Top, .ColumnCount = 4, .AutoSize = True}
        layout.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 105))
        layout.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 145))
        layout.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 105))
        layout.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 145))

        AddRow(layout, "名前", _nameBox, "現在値", _valueBox)
        AddRow(layout, "目標(0=なし)", _goalBox, "増減ステップ", _stepBox)
        For Each box In {_valueBox, _goalBox, _stepBox}
            box.Minimum = 0
            box.Maximum = 1000000000
            box.Width = 135
        Next
        _stepBox.Minimum = 1
        _nameBox.Width = 135

        Dim opsPanel As New FlowLayoutPanel With {.Dock = DockStyle.Top, .Height = 42, .Padding = New Padding(0, 6, 0, 0)}
        Dim plusButton As New Button With {.Text = "+ 加算", .Width = 130, .Height = 38, .Font = New Font("Yu Gothic UI", 12.0F, FontStyle.Bold)}
        AddHandler plusButton.Click, Sub(s, e) ApplyAction("加算")
        Dim minusButton As New Button With {.Text = "- 減算", .Width = 130, .Height = 38, .Font = New Font("Yu Gothic UI", 12.0F, FontStyle.Bold)}
        AddHandler minusButton.Click, Sub(s, e) ApplyAction("減算")
        Dim resetButton As New Button With {.Text = "リセット(0)", .Width = 130, .Height = 38}
        AddHandler resetButton.Click, Sub(s, e) ApplyAction("リセット")
        opsPanel.Controls.AddRange({plusButton, minusButton, resetButton})

        Dim hotkeyLabel As New Label With {
            .Text = "グローバルホットキー(例: Ctrl+Shift+F9 / Alt+NumPad1 / F10)。空欄は未設定。",
            .Dock = DockStyle.Top, .Height = 22, .Padding = New Padding(0, 3, 0, 0)}
        Dim hotkeyLayout As New TableLayoutPanel With {.Dock = DockStyle.Top, .ColumnCount = 4, .AutoSize = True}
        hotkeyLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 105))
        hotkeyLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 145))
        hotkeyLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 105))
        hotkeyLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 145))
        AddRow(hotkeyLayout, "加算キー", _hotkeyUpBox, "減算キー", _hotkeyDownBox)
        AddRow(hotkeyLayout, "リセットキー", _hotkeyResetBox, "", New Label())
        _hotkeyUpBox.Width = 135 : _hotkeyDownBox.Width = 135 : _hotkeyResetBox.Width = 135
        Dim applyHotkeyButton As New Button With {.Text = "ホットキーを適用", .Width = 170, .Height = 30}
        AddHandler applyHotkeyButton.Click, Sub(s, e)
                                                SaveEditor()
                                                RegisterAllHotkeys()
                                            End Sub

        Dim templateLabel As New Label With {
            .Text = "txt書式テンプレート({name} {value} {goal} {remaining} {percent} {step})",
            .Dock = DockStyle.Top, .Height = 22, .Padding = New Padding(0, 4, 0, 0)}
        _templateBox.Dock = DockStyle.Top
        _templateBox.Height = 24
        AddHandler _templateBox.TextChanged, Sub(s, e)
                                                 If Not _loading Then
                                                     _set.Template = _templateBox.Text
                                                     RefreshPreview()
                                                 End If
                                             End Sub
        Dim outputLabel As New Label With {.Text = "txt出力先フォルダ(値が変わるたび自動で書き出します)",
            .Dock = DockStyle.Top, .Height = 22, .Padding = New Padding(0, 3, 0, 0)}
        _outputBox.Dock = DockStyle.Top
        _outputBox.Height = 24
        AddHandler _outputBox.TextChanged, Sub(s, e)
                                               If Not _loading Then _set.OutputFolder = _outputBox.Text.Trim()
                                           End Sub

        Dim previewLabel As New Label With {.Text = "プレビュー(txtに出力される内容)", .Dock = DockStyle.Top, .Height = 22, .Padding = New Padding(0, 4, 0, 0)}
        _previewBox.Dock = DockStyle.Top
        _previewBox.Height = 62
        _previewBox.Multiline = True
        _previewBox.ReadOnly = True
        _previewBox.ScrollBars = ScrollBars.Vertical
        _previewBox.Font = New Font("Consolas", 11.0F)

        Dim historyLabel As New Label With {.Text = "セッション履歴", .Dock = DockStyle.Top, .Height = 22, .Padding = New Padding(0, 4, 0, 0)}
        _historyBox.Dock = DockStyle.Top
        _historyBox.Height = 48

        ' Dock=Top は後から追加したものが上に来るため逆順に追加する
        rightPanel.Controls.Add(_historyBox)
        rightPanel.Controls.Add(historyLabel)
        rightPanel.Controls.Add(_previewBox)
        rightPanel.Controls.Add(previewLabel)
        AddProPanels(rightPanel)
        rightPanel.Controls.Add(_outputBox)
        rightPanel.Controls.Add(outputLabel)
        rightPanel.Controls.Add(_templateBox)
        rightPanel.Controls.Add(templateLabel)
        rightPanel.Controls.Add(applyHotkeyButton)
        rightPanel.Controls.Add(hotkeyLayout)
        rightPanel.Controls.Add(hotkeyLabel)
        rightPanel.Controls.Add(opsPanel)
        rightPanel.Controls.Add(layout)
        split.Panel2.Controls.Add(rightPanel)

        Dim adItems = HouseAds.CommonItems()
        adItems.Insert(0, New HouseAdItem("有料版ではカウンター無制限・HTMLオーバーレイ・履歴CSV・プロファイルが使えます(980円・買い切り・広告なし) BOOTHで見る", "https://yuta-vtuber.booth.pm/"))
        Dim adBanner As New HouseAdBanner(adItems)
        Controls.Add(split)
        Controls.Add(_status)
        Controls.Add(adBanner)
        Controls.Add(toolbar)
        Controls.Add(note)
        AddHandler Shown, Sub(s, e)
                              split.SplitterDistance = 400
                              OnShownExtra()
                              If Not _demoMode Then RegisterAllHotkeys()
                          End Sub
        AddHandler FormClosed, Sub(s, e) UnregisterAllHotkeys()

        AddHandler _nameBox.TextChanged, Sub(s, e) SaveEditor()
        AddHandler _valueBox.ValueChanged, Sub(s, e) SaveEditor()
        AddHandler _goalBox.ValueChanged, Sub(s, e) SaveEditor()
        AddHandler _stepBox.ValueChanged, Sub(s, e) SaveEditor()

        _set.Counters.Add(New CounterItem With {.Name = "死亡回数", .Value = 0, .Goal = 100, .StepValue = 1,
            .HotkeyUp = "Ctrl+Shift+F9", .HotkeyDown = "Ctrl+Shift+F10", .HotkeyReset = "Ctrl+Shift+F11"})
        _selectedIndex = 0
        RefreshAll()
    End Sub

    ' 有料版で差し替えるためのフック(無料版では何もしない)。
    Protected Overridable Sub AddProToolbarButtons(toolbar As FlowLayoutPanel)
    End Sub

    Protected Overridable Sub AddProPanels(rightPanel As Panel)
    End Sub

    Protected Overridable Sub OnCountersChanged()
    End Sub

    Protected Overridable Sub OnShownExtra()
    End Sub

    Private Sub AddRow(layout As TableLayoutPanel, label1 As String, control1 As Control,
                       label2 As String, control2 As Control)
        Dim row = layout.RowCount
        layout.RowCount = row + 1
        layout.RowStyles.Add(New RowStyle(SizeType.Absolute, 28))
        layout.Controls.Add(New Label With {.Text = label1, .Dock = DockStyle.Fill, .Padding = New Padding(0, 6, 0, 0)}, 0, row)
        control1.Dock = DockStyle.Left
        layout.Controls.Add(control1, 1, row)
        layout.Controls.Add(New Label With {.Text = label2, .Dock = DockStyle.Fill, .Padding = New Padding(0, 6, 0, 0)}, 2, row)
        control2.Dock = DockStyle.Left
        layout.Controls.Add(control2, 3, row)
    End Sub

    Public Overridable Sub LoadDemo()
        _demoMode = True
        _set = TestDataFactory.DemoSet()
        _history.Clear()
        _history.AddRange(TestDataFactory.DemoHistory())
        _selectedIndex = 0
        RefreshAll()
        _status.Text = "デモ表示中: 死亡回数37/100、周回数3/5。ホットキーでゲーム中でも加算できます。"
    End Sub

    Protected Function SelectedCounter() As CounterItem
        If _selectedIndex < 0 OrElse _selectedIndex >= _set.Counters.Count Then Return Nothing
        Return _set.Counters(_selectedIndex)
    End Function

    Protected Sub RefreshAll()
        _loading = True
        _list.Items.Clear()
        For Each c In _set.Counters
            Dim item As New ListViewItem(c.Name)
            item.SubItems.Add(c.Value.ToString())
            item.SubItems.Add(If(c.Goal > 0, c.Goal.ToString(), "-"))
            item.SubItems.Add(If(c.IsGoalReached, "達成!", ""))
            _list.Items.Add(item)
        Next
        If _selectedIndex >= 0 AndAlso _selectedIndex < _list.Items.Count Then
            _list.Items(_selectedIndex).Selected = True
        End If
        _templateBox.Text = _set.Template
        _outputBox.Text = _set.OutputFolder
        _loading = False
        LoadEditor()
        RefreshPreview()
        RefreshHistory()
        _addButton.Enabled = CounterEngine.CanAddCounter(_set.Counters.Count, IsPro)
        _deleteButton.Enabled = _set.Counters.Count > 0
    End Sub

    Private Sub LoadEditor()
        Dim c = SelectedCounter()
        _loading = True
        If c Is Nothing Then
            _nameBox.Text = "" : _valueBox.Value = 0 : _goalBox.Value = 0 : _stepBox.Value = 1
            _hotkeyUpBox.Text = "" : _hotkeyDownBox.Text = "" : _hotkeyResetBox.Text = ""
        Else
            _nameBox.Text = c.Name
            _valueBox.Value = c.Value
            _goalBox.Value = c.Goal
            _stepBox.Value = Math.Max(1, c.StepValue)
            _hotkeyUpBox.Text = c.HotkeyUp
            _hotkeyDownBox.Text = c.HotkeyDown
            _hotkeyResetBox.Text = c.HotkeyReset
        End If
        _loading = False
    End Sub

    Private Sub SaveEditor()
        If _loading Then Return
        Dim c = SelectedCounter()
        If c Is Nothing Then Return
        c.Name = _nameBox.Text
        c.Value = CInt(_valueBox.Value)
        c.Goal = CInt(_goalBox.Value)
        c.StepValue = CInt(_stepBox.Value)
        c.HotkeyUp = _hotkeyUpBox.Text.Trim()
        c.HotkeyDown = _hotkeyDownBox.Text.Trim()
        c.HotkeyReset = _hotkeyResetBox.Text.Trim()
        CounterEngine.NormalizeCounter(c)
        RefreshListOnly()
        RefreshPreview()
    End Sub

    Private Sub RefreshListOnly()
        For i = 0 To Math.Min(_list.Items.Count, _set.Counters.Count) - 1
            Dim c = _set.Counters(i)
            _list.Items(i).Text = c.Name
            _list.Items(i).SubItems(1).Text = c.Value.ToString()
            _list.Items(i).SubItems(2).Text = If(c.Goal > 0, c.Goal.ToString(), "-")
            _list.Items(i).SubItems(3).Text = If(c.IsGoalReached, "達成!", "")
        Next
    End Sub

    Protected Overridable Function RenderPreviewText() As String
        Return CounterEngine.RenderAllText(_set)
    End Function

    Private Sub RefreshPreview()
        _previewBox.Text = RenderPreviewText().Replace(vbLf, vbCrLf)
    End Sub

    Private Sub RefreshHistory()
        _historyBox.Items.Clear()
        For i = _history.Count - 1 To 0 Step -1
            Dim h = _history(i)
            _historyBox.Items.Add(h.Timestamp.ToString("HH:mm:ss") & " " & h.CounterName &
                                  " " & h.Action & " " & h.BeforeValue & " -> " & h.AfterValue)
        Next
    End Sub

    Protected Sub SetStatus(text As String)
        _status.Text = text
    End Sub

    Private Sub AddCounter()
        If Not CounterEngine.CanAddCounter(_set.Counters.Count, IsPro) Then
            _status.Text = "無料版はカウンター2個までです。有料版では無制限に作れます。"
            Return
        End If
        _set.Counters.Add(New CounterItem With {
            .Name = "カウンター" & (_set.Counters.Count + 1), .Value = 0, .Goal = 0, .StepValue = 1})
        _selectedIndex = _set.Counters.Count - 1
        RefreshAll()
        RegisterAllHotkeys()
        _status.Text = "カウンターを追加しました。名前・目標・ホットキーを設定してください。"
    End Sub

    Private Sub DeleteCounter()
        Dim c = SelectedCounter()
        If c Is Nothing Then Return
        Dim answer = MessageBox.Show("「" & c.Name & "」を削除しますか?", "確認",
                                     MessageBoxButtons.YesNo, MessageBoxIcon.Question)
        If answer <> DialogResult.Yes Then Return
        _set.Counters.RemoveAt(_selectedIndex)
        _selectedIndex = Math.Min(_selectedIndex, _set.Counters.Count - 1)
        RefreshAll()
        RegisterAllHotkeys()
        _status.Text = "削除しました。"
    End Sub

    Protected Sub ApplyAction(action As String)
        Dim c = SelectedCounter()
        If c Is Nothing Then
            _status.Text = "先にカウンターを選択してください。"
            Return
        End If
        ApplyActionTo(_selectedIndex, action)
    End Sub

    Protected Sub ApplyActionTo(index As Integer, action As String)
        If index < 0 OrElse index >= _set.Counters.Count Then Return
        Dim c = _set.Counters(index)
        Select Case action
            Case "加算" : CounterEngine.Increment(c, _history)
            Case "減算" : CounterEngine.Decrement(c, _history)
            Case "リセット" : CounterEngine.ResetCounter(c, _history)
        End Select
        If index = _selectedIndex Then LoadEditor()
        RefreshListOnly()
        RefreshPreview()
        RefreshHistory()
        WriteTxt(False)
        OnCountersChanged()
        _status.Text = c.Name & ": " & c.Value & If(c.IsGoalReached, " (目標達成!)", "")
    End Sub

    Private Sub SavePresetDialog()
        SaveEditor()
        Using dialog As New SaveFileDialog With {
            .Filter = "プリセットJSON (*.json)|*.json", .FileName = "counter-preset.json"}
            If dialog.ShowDialog() <> DialogResult.OK Then Return
            Try
                CounterEngine.SavePreset(_set, dialog.FileName)
                _status.Text = "プリセットを保存しました: " & dialog.FileName
            Catch ex As Exception
                _status.Text = "保存に失敗しました: " & ex.Message
            End Try
        End Using
    End Sub

    Private Sub LoadPresetDialog()
        Using dialog As New OpenFileDialog With {.Filter = "プリセットJSON (*.json)|*.json"}
            If dialog.ShowDialog() <> DialogResult.OK Then Return
            Dim err As String = ""
            Dim loaded = CounterEngine.LoadPreset(dialog.FileName, err)
            If loaded Is Nothing Then
                _status.Text = err
                Return
            End If
            If Not IsPro AndAlso loaded.Counters.Count > CounterEngine.FreeCounterLimit Then
                loaded.Counters = loaded.Counters.GetRange(0, CounterEngine.FreeCounterLimit)
                _status.Text = "無料版は2個までなので、先頭2個だけ読み込みました。"
            Else
                _status.Text = "プリセットを読み込みました: " & dialog.FileName
            End If
            _set = loaded
            _selectedIndex = If(_set.Counters.Count > 0, 0, -1)
            RefreshAll()
            RegisterAllHotkeys()
        End Using
    End Sub

    Private Sub ChooseOutputFolder()
        Using dialog As New FolderBrowserDialog With {.Description = "OBS用txtの出力先フォルダ"}
            If dialog.ShowDialog() <> DialogResult.OK Then Return
            _set.OutputFolder = dialog.SelectedPath
            _outputBox.Text = dialog.SelectedPath
            WriteTxt(True)
        End Using
    End Sub

    Protected Sub WriteTxt(notify As Boolean)
        If String.IsNullOrWhiteSpace(_set.OutputFolder) Then
            If notify Then _status.Text = "先にtxt出力先フォルダを選んでください。"
            Return
        End If
        Try
            Dim written = CounterEngine.WriteTxtFiles(_set, _set.OutputFolder)
            If notify Then _status.Text = "txtを出力しました(" & written.Count & "ファイル): " & _set.OutputFolder
        Catch ex As Exception
            _status.Text = "txt出力に失敗しました: " & ex.Message
        End Try
    End Sub

    ' ===== グローバルホットキー =====

    Protected Sub RegisterAllHotkeys()
        UnregisterAllHotkeys()
        If Not IsHandleCreated Then Return
        Dim errors As New List(Of String)()
        Dim registered = 0
        For i = 0 To _set.Counters.Count - 1
            Dim c = _set.Counters(i)
            registered += RegisterOne(i, "加算", c.HotkeyUp, c.Name, errors)
            registered += RegisterOne(i, "減算", c.HotkeyDown, c.Name, errors)
            registered += RegisterOne(i, "リセット", c.HotkeyReset, c.Name, errors)
        Next
        If errors.Count > 0 Then
            _status.Text = "ホットキー注意: " & errors.Count & "件登録できませんでした(競合の可能性)。詳細: " & errors(0)
        ElseIf registered > 0 Then
            _status.Text = "ホットキー" & registered & "件を登録しました。ゲーム中でも効きます。"
        End If
    End Sub

    Private Function RegisterOne(index As Integer, action As String, hotkeyText As String,
                                 counterName As String, errors As List(Of String)) As Integer
        If String.IsNullOrWhiteSpace(hotkeyText) Then Return 0
        Dim spec = CounterEngine.ParseHotkey(hotkeyText)
        If Not spec.IsValid Then
            errors.Add(counterName & "の" & action & "キー「" & hotkeyText & "」: " & spec.ErrorMessage)
            Return 0
        End If
        Dim id = _nextHotkeyId
        _nextHotkeyId += 1
        If RegisterHotKey(Handle, id, spec.Modifiers Or CounterEngine.ModNoRepeat, spec.VirtualKey) Then
            _hotkeyMap(id) = Tuple.Create(index, action)
            Return 1
        Else
            errors.Add(counterName & "の" & action & "キー「" & spec.Normalized &
                       "」は他アプリと競合している可能性があります。")
            Return 0
        End If
    End Function

    Private Sub UnregisterAllHotkeys()
        If IsHandleCreated Then
            For Each id In _hotkeyMap.Keys
                UnregisterHotKey(Handle, id)
            Next
        End If
        _hotkeyMap.Clear()
    End Sub

    Protected Overrides Sub WndProc(ByRef m As Message)
        Const WM_HOTKEY As Integer = &H312
        If m.Msg = WM_HOTKEY Then
            Dim id = m.WParam.ToInt32()
            Dim entry As Tuple(Of Integer, String) = Nothing
            If _hotkeyMap.TryGetValue(id, entry) Then
                ApplyActionTo(entry.Item1, entry.Item2)
            End If
        End If
        MyBase.WndProc(m)
    End Sub
End Class
