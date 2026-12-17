Imports System
Imports System.Collections.Generic
Imports System.Globalization
Imports System.IO
Imports System.Text
Imports System.Text.Json
Imports System.Text.Json.Nodes

' 周回・死亡カウンター工房 共通ロジック(無料版/有料版で共有)。
' 外部送信なし。すべてローカル処理。
Public Module CounterEngine

    Public Const FreeCounterLimit As Integer = 2

    ' ===== カウンター操作 =====

    Public Function CanAddCounter(currentCount As Integer, isPro As Boolean) As Boolean
        If isPro Then Return True
        Return currentCount < FreeCounterLimit
    End Function

    Public Sub NormalizeCounter(c As CounterItem)
        If c Is Nothing Then Return
        If c.Name Is Nothing Then c.Name = ""
        If c.Value < 0 Then c.Value = 0
        If c.Goal < 0 Then c.Goal = 0
        If c.StepValue < 1 Then c.StepValue = 1
        If c.HotkeyUp Is Nothing Then c.HotkeyUp = ""
        If c.HotkeyDown Is Nothing Then c.HotkeyDown = ""
        If c.HotkeyReset Is Nothing Then c.HotkeyReset = ""
    End Sub

    Public Function Increment(c As CounterItem, history As List(Of HistoryEntry)) As Integer
        NormalizeCounter(c)
        Dim before = c.Value
        c.Value = before + c.StepValue
        AddHistory(history, c, "加算", before, c.Value)
        Return c.Value
    End Function

    Public Function Decrement(c As CounterItem, history As List(Of HistoryEntry)) As Integer
        NormalizeCounter(c)
        Dim before = c.Value
        c.Value = Math.Max(0, before - c.StepValue)
        AddHistory(history, c, "減算", before, c.Value)
        Return c.Value
    End Function

    Public Function ResetCounter(c As CounterItem, history As List(Of HistoryEntry)) As Integer
        NormalizeCounter(c)
        Dim before = c.Value
        c.Value = 0
        AddHistory(history, c, "リセット", before, c.Value)
        Return c.Value
    End Function

    Private Sub AddHistory(history As List(Of HistoryEntry), c As CounterItem,
                           action As String, before As Integer, after As Integer)
        If history Is Nothing Then Return
        history.Add(New HistoryEntry With {
            .Timestamp = DateTime.Now, .CounterName = c.Name, .Action = action,
            .BeforeValue = before, .AfterValue = after})
    End Sub

    ' ===== 書式テンプレート =====
    ' {name} {value} {goal} {remaining} {percent} {step}
    ' 目標なし(Goal=0)のとき {goal} {remaining} {percent} は「-」。
    ' 未知のプレースホルダはそのまま残す。

    Public Function ExpandTemplate(template As String, c As CounterItem) As String
        If String.IsNullOrEmpty(template) OrElse c Is Nothing Then Return ""
        NormalizeCounter(c)
        Dim goalText = If(c.Goal > 0, c.Goal.ToString(CultureInfo.InvariantCulture), "-")
        Dim remainingText = If(c.Goal > 0, Math.Max(0, c.Goal - c.Value).ToString(CultureInfo.InvariantCulture), "-")
        Dim percentText = "-"
        If c.Goal > 0 Then
            Dim pct = CInt(Math.Floor(c.Value * 100.0 / c.Goal))
            percentText = pct.ToString(CultureInfo.InvariantCulture) & "%"
        End If
        Dim result = template
        result = result.Replace("{name}", c.Name)
        result = result.Replace("{value}", c.Value.ToString(CultureInfo.InvariantCulture))
        result = result.Replace("{goal}", goalText)
        result = result.Replace("{remaining}", remainingText)
        result = result.Replace("{percent}", percentText)
        result = result.Replace("{step}", c.StepValue.ToString(CultureInfo.InvariantCulture))
        Return result
    End Function

    ' 全カウンター分を改行で連結したまとめテキスト。
    Public Function RenderAllText(counterSet As CounterSet) As String
        If counterSet Is Nothing OrElse counterSet.Counters.Count = 0 Then Return ""
        Dim lines As New List(Of String)()
        For Each c In counterSet.Counters
            lines.Add(ExpandTemplate(counterSet.Template, c))
        Next
        Return String.Join(vbLf, lines)
    End Function

    ' ===== txt出力(OBSテキストソース用) =====

    Public Function SafeFileName(name As String) As String
        Dim base = If(String.IsNullOrWhiteSpace(name), "counter", name.Trim())
        For Each ch In Path.GetInvalidFileNameChars()
            base = base.Replace(ch, "_"c)
        Next
        If base = "" Then base = "counter"
        Return base
    End Function

    ' カウンター別txt + counters.txt(まとめ)を書き出す。書いたパス一覧を返す。
    Public Function WriteTxtFiles(counterSet As CounterSet, outputFolder As String) As List(Of String)
        Dim written As New List(Of String)()
        If counterSet Is Nothing OrElse String.IsNullOrWhiteSpace(outputFolder) Then Return written
        Directory.CreateDirectory(outputFolder)
        For Each c In counterSet.Counters
            Dim filePath = Path.Combine(outputFolder, SafeFileName(c.Name) & ".txt")
            File.WriteAllText(filePath, ExpandTemplate(counterSet.Template, c), New UTF8Encoding(False))
            written.Add(filePath)
        Next
        Dim allPath = Path.Combine(outputFolder, "counters.txt")
        File.WriteAllText(allPath, RenderAllText(counterSet), New UTF8Encoding(False))
        written.Add(allPath)
        Return written
    End Function

    ' ===== JSON保存/読込 =====

    Public Function ToJson(counterSet As CounterSet) As String
        Dim root As New JsonObject()
        root("profileName") = counterSet.ProfileName
        root("template") = counterSet.Template
        root("achievedTemplate") = counterSet.AchievedTemplate
        root("outputFolder") = counterSet.OutputFolder
        Dim arr As New JsonArray()
        For Each c In counterSet.Counters
            NormalizeCounter(c)
            Dim o As New JsonObject()
            o("name") = c.Name
            o("value") = c.Value
            o("goal") = c.Goal
            o("step") = c.StepValue
            o("hotkeyUp") = c.HotkeyUp
            o("hotkeyDown") = c.HotkeyDown
            o("hotkeyReset") = c.HotkeyReset
            arr.Add(o)
        Next
        root("counters") = arr
        Return root.ToJsonString(New JsonSerializerOptions With {.WriteIndented = True})
    End Function

    ' 壊れたJSONは例外にせず errorMessage に理由を入れて Nothing を返す。
    Public Function FromJson(json As String, ByRef errorMessage As String) As CounterSet
        errorMessage = ""
        If String.IsNullOrWhiteSpace(json) Then
            errorMessage = "JSONが空です。"
            Return Nothing
        End If
        Try
            Dim node = JsonNode.Parse(json)
            Dim root = TryCast(node, JsonObject)
            If root Is Nothing Then
                errorMessage = "JSONの形式が想定と違います。"
                Return Nothing
            End If
            Dim result As New CounterSet With {
                .ProfileName = GetString(root, "profileName", "既定"),
                .Template = GetString(root, "template", "{name}: {value} / {goal}"),
                .AchievedTemplate = GetString(root, "achievedTemplate", "{name}: {value} 達成!"),
                .OutputFolder = GetString(root, "outputFolder", "")}
            Dim arr = TryCast(root("counters"), JsonArray)
            If arr IsNot Nothing Then
                For Each item In arr
                    Dim o = TryCast(item, JsonObject)
                    If o Is Nothing Then Continue For
                    Dim c As New CounterItem With {
                        .Name = GetString(o, "name", ""),
                        .Value = GetInt(o, "value", 0),
                        .Goal = GetInt(o, "goal", 0),
                        .StepValue = GetInt(o, "step", 1),
                        .HotkeyUp = GetString(o, "hotkeyUp", ""),
                        .HotkeyDown = GetString(o, "hotkeyDown", ""),
                        .HotkeyReset = GetString(o, "hotkeyReset", "")}
                    NormalizeCounter(c)
                    result.Counters.Add(c)
                Next
            End If
            Return result
        Catch ex As Exception
            errorMessage = "JSONを読み込めませんでした: " & ex.Message
            Return Nothing
        End Try
    End Function

    Private Function GetString(o As JsonObject, key As String, fallback As String) As String
        Dim n = o(key)
        If n Is Nothing Then Return fallback
        Try
            Dim s = n.GetValue(Of String)()
            Return If(s, fallback)
        Catch
            Return fallback
        End Try
    End Function

    Private Function GetInt(o As JsonObject, key As String, fallback As Integer) As Integer
        Dim n = o(key)
        If n Is Nothing Then Return fallback
        Try
            Return n.GetValue(Of Integer)()
        Catch
            Try
                Return CInt(Math.Round(n.GetValue(Of Double)()))
            Catch
                Return fallback
            End Try
        End Try
    End Function

    Public Sub SavePreset(counterSet As CounterSet, filePath As String)
        Dim dir = Path.GetDirectoryName(Path.GetFullPath(filePath))
        Directory.CreateDirectory(dir)
        File.WriteAllText(filePath, ToJson(counterSet), New UTF8Encoding(False))
    End Sub

    Public Function LoadPreset(filePath As String, ByRef errorMessage As String) As CounterSet
        errorMessage = ""
        Try
            If Not File.Exists(filePath) Then
                errorMessage = "ファイルが見つかりません: " & filePath
                Return Nothing
            End If
            Return FromJson(File.ReadAllText(filePath, Encoding.UTF8), errorMessage)
        Catch ex As Exception
            errorMessage = "読み込みに失敗しました: " & ex.Message
            Return Nothing
        End Try
    End Function

    ' ===== ホットキー文字列パース =====
    ' 例: Ctrl+Shift+F9 / Alt+NumPad1 / F10 / Win+Ctrl+A
    ' 修飾キー: Ctrl, Alt, Shift, Win。キーは1個だけ。

    Public Const ModAlt As UInteger = &H1UI
    Public Const ModControl As UInteger = &H2UI
    Public Const ModShift As UInteger = &H4UI
    Public Const ModWin As UInteger = &H8UI
    Public Const ModNoRepeat As UInteger = &H4000UI

    Public Function ParseHotkey(text As String) As HotkeySpec
        Dim spec As New HotkeySpec()
        If String.IsNullOrWhiteSpace(text) Then
            spec.ErrorMessage = "ホットキーが空です。"
            Return spec
        End If
        Dim parts = text.Split("+"c)
        Dim modifiers As UInteger = 0UI
        Dim modNames As New List(Of String)()
        Dim keyName As String = Nothing
        For Each raw In parts
            Dim part = raw.Trim()
            If part = "" Then
                spec.ErrorMessage = "「+」の前後が空です: " & text
                Return spec
            End If
            Select Case part.ToLowerInvariant()
                Case "ctrl", "control"
                    If (modifiers And ModControl) <> 0UI Then
                        spec.ErrorMessage = "修飾キーが重複しています: Ctrl"
                        Return spec
                    End If
                    modifiers = modifiers Or ModControl
                    modNames.Add("Ctrl")
                Case "alt"
                    If (modifiers And ModAlt) <> 0UI Then
                        spec.ErrorMessage = "修飾キーが重複しています: Alt"
                        Return spec
                    End If
                    modifiers = modifiers Or ModAlt
                    modNames.Add("Alt")
                Case "shift"
                    If (modifiers And ModShift) <> 0UI Then
                        spec.ErrorMessage = "修飾キーが重複しています: Shift"
                        Return spec
                    End If
                    modifiers = modifiers Or ModShift
                    modNames.Add("Shift")
                Case "win", "windows"
                    If (modifiers And ModWin) <> 0UI Then
                        spec.ErrorMessage = "修飾キーが重複しています: Win"
                        Return spec
                    End If
                    modifiers = modifiers Or ModWin
                    modNames.Add("Win")
                Case Else
                    If keyName IsNot Nothing Then
                        spec.ErrorMessage = "キーは1個だけ指定してください: " & keyName & " と " & part
                        Return spec
                    End If
                    keyName = part
            End Select
        Next
        If keyName Is Nothing Then
            spec.ErrorMessage = "修飾キーだけではホットキーになりません。キーを1個足してください。"
            Return spec
        End If
        Dim vk As UInteger
        Dim normalizedKey As String = ""
        If Not TryGetVirtualKey(keyName, vk, normalizedKey) Then
            spec.ErrorMessage = "知らないキー名です: " & keyName &
                "(F1-F24、A-Z、0-9、NumPad0-9、Space、Enter、矢印キー等が使えます)"
            Return spec
        End If
        spec.IsValid = True
        spec.Modifiers = modifiers
        spec.VirtualKey = vk
        Dim allParts As New List(Of String)(modNames) From {normalizedKey}
        spec.Normalized = String.Join("+", allParts)
        Return spec
    End Function

    Private Function TryGetVirtualKey(keyName As String, ByRef vk As UInteger, ByRef normalized As String) As Boolean
        vk = 0UI
        normalized = ""
        Dim upper = keyName.ToUpperInvariant()
        ' F1-F24
        If upper.Length >= 2 AndAlso upper(0) = "F"c Then
            Dim n As Integer
            If Integer.TryParse(upper.Substring(1), n) AndAlso n >= 1 AndAlso n <= 24 Then
                vk = CUInt(&H70 + (n - 1))
                normalized = "F" & n.ToString(CultureInfo.InvariantCulture)
                Return True
            End If
        End If
        ' A-Z
        If upper.Length = 1 AndAlso upper(0) >= "A"c AndAlso upper(0) <= "Z"c Then
            vk = CUInt(AscW(upper(0)))
            normalized = upper
            Return True
        End If
        ' 0-9
        If upper.Length = 1 AndAlso upper(0) >= "0"c AndAlso upper(0) <= "9"c Then
            vk = CUInt(AscW(upper(0)))
            normalized = upper
            Return True
        End If
        ' NumPad0-9
        If upper.StartsWith("NUMPAD") AndAlso upper.Length = 7 AndAlso
           upper(6) >= "0"c AndAlso upper(6) <= "9"c Then
            Dim n = AscW(upper(6)) - AscW("0"c)
            vk = CUInt(&H60 + n)
            normalized = "NumPad" & n.ToString(CultureInfo.InvariantCulture)
            Return True
        End If
        Select Case upper
            Case "SPACE"
                vk = &H20UI : normalized = "Space"
            Case "ENTER", "RETURN"
                vk = &HDUI : normalized = "Enter"
            Case "ESC", "ESCAPE"
                vk = &H1BUI : normalized = "Esc"
            Case "TAB"
                vk = &H9UI : normalized = "Tab"
            Case "LEFT"
                vk = &H25UI : normalized = "Left"
            Case "UP"
                vk = &H26UI : normalized = "Up"
            Case "RIGHT"
                vk = &H27UI : normalized = "Right"
            Case "DOWN"
                vk = &H28UI : normalized = "Down"
            Case "HOME"
                vk = &H24UI : normalized = "Home"
            Case "END"
                vk = &H23UI : normalized = "End"
            Case "PAGEUP", "PGUP"
                vk = &H21UI : normalized = "PageUp"
            Case "PAGEDOWN", "PGDN"
                vk = &H22UI : normalized = "PageDown"
            Case "INSERT", "INS"
                vk = &H2DUI : normalized = "Insert"
            Case "DELETE", "DEL"
                vk = &H2EUI : normalized = "Delete"
            Case Else
                Return False
        End Select
        Return True
    End Function
End Module
