Imports System
Imports System.Collections.Generic
Imports System.IO
Imports System.Text

' --selftest(無料版): ダミーデータで受け入れ基準を機械判定する。
Public Module SelfTestRunner
    Private _pass As Integer
    Private _fail As Integer
    Private ReadOnly _lines As New List(Of String)()

    Private Sub Check(name As String, ok As Boolean, detail As String)
        If ok Then _pass += 1 Else _fail += 1
        _lines.Add(If(ok, "PASS", "FAIL") & ": " & name & If(detail = "", "", " (" & detail & ")"))
    End Sub

    Public Function Run(outDir As String) As Integer
        _pass = 0 : _fail = 0 : _lines.Clear()
        Try
            Dim history As New List(Of HistoryEntry)()
            Dim c As New CounterItem With {.Name = "死亡回数", .Value = 10, .Goal = 100, .StepValue = 1}
            Check("加算ステップ1", CounterEngine.Increment(c, history) = 11, c.Value.ToString())
            c.StepValue = 5
            Check("加算ステップ5", CounterEngine.Increment(c, history) = 16, c.Value.ToString())
            Check("減算ステップ5", CounterEngine.Decrement(c, history) = 11, c.Value.ToString())
            c.Value = 3
            Check("減算で下限0(ステップより小さい値)", CounterEngine.Decrement(c, history) = 0, c.Value.ToString())
            Check("0から減算しても0", CounterEngine.Decrement(c, history) = 0, c.Value.ToString())
            c.Value = 42
            Check("リセットで0", CounterEngine.ResetCounter(c, history) = 0, c.Value.ToString())
            Check("履歴に記録される", history.Count = 6 AndAlso history(0).Action = "加算" AndAlso
                  history(0).BeforeValue = 10 AndAlso history(0).AfterValue = 11, history.Count & "件")

            Dim g As New CounterItem With {.Name = "周回数", .Value = 3, .Goal = 5, .StepValue = 1}
            Check("目標未満は未達成", Not g.IsGoalReached, "")
            g.Value = 5
            Check("目標ちょうどで達成", g.IsGoalReached, "")
            g.Value = 7
            Check("目標超過でも達成", g.IsGoalReached, "")
            g.Goal = 0
            Check("目標0は未達成扱い", Not g.IsGoalReached, "")

            Dim t As New CounterItem With {.Name = "死亡回数", .Value = 37, .Goal = 100, .StepValue = 1}
            Dim expanded = CounterEngine.ExpandTemplate("{name}: {value} / {goal} (残り{remaining}・{percent})", t)
            Check("テンプレート展開の期待文字列一致", expanded = "死亡回数: 37 / 100 (残り63・37%)", expanded)
            Dim expanded2 = CounterEngine.ExpandTemplate("{name} +{step}回ずつ", t)
            Check("テンプレート{step}展開", expanded2 = "死亡回数 +1回ずつ", expanded2)
            Dim noGoal As New CounterItem With {.Name = "勝ち数", .Value = 8, .Goal = 0, .StepValue = 1}
            Dim expanded3 = CounterEngine.ExpandTemplate("{name}: {value} / {goal} 残り{remaining} {percent}", noGoal)
            Check("目標なしは「-」表示", expanded3 = "勝ち数: 8 / - 残り- -", expanded3)
            Check("未知プレースホルダはそのまま",
                  CounterEngine.ExpandTemplate("{name} {unknown}", t) = "死亡回数 {unknown}", "")
            Check("空テンプレートは空文字", CounterEngine.ExpandTemplate("", t) = "", "")

            Dim demo = TestDataFactory.DemoSet()
            demo.OutputFolder = "C:\OBS\counter"
            Dim json = CounterEngine.ToJson(demo)
            Dim err As String = ""
            Dim loaded = CounterEngine.FromJson(json, err)
            Check("JSONラウンドトリップ成功", loaded IsNot Nothing AndAlso err = "", err)
            If loaded IsNot Nothing Then
                Check("JSON内容一致(名前・値・目標・ステップ)",
                      loaded.Counters.Count = 2 AndAlso loaded.Counters(0).Name = "死亡回数" AndAlso
                      loaded.Counters(0).Value = 37 AndAlso loaded.Counters(0).Goal = 100 AndAlso
                      loaded.Counters(0).StepValue = 1 AndAlso loaded.Counters(1).Name = "周回数", "")
                Check("JSON内容一致(ホットキー・テンプレート・出力先)",
                      loaded.Counters(0).HotkeyUp = "Ctrl+Shift+F9" AndAlso
                      loaded.Template = demo.Template AndAlso loaded.OutputFolder = "C:\OBS\counter", "")
            End If
            Dim badErr As String = ""
            Dim bad = CounterEngine.FromJson("{壊れたJSON", badErr)
            Check("壊れたJSONはエラー返却(例外なし)", bad Is Nothing AndAlso badErr <> "", badErr)
            Dim emptyErr As String = ""
            Check("空JSONはエラー返却", CounterEngine.FromJson("", emptyErr) Is Nothing AndAlso emptyErr <> "", "")
            Dim fixErr As String = ""
            Dim fixedSet = CounterEngine.FromJson(
                "{""counters"":[{""name"":""x"",""value"":-5,""goal"":-1,""step"":0}]}", fixErr)
            Check("負の値・ステップ0は補正される",
                  fixedSet IsNot Nothing AndAlso fixedSet.Counters(0).Value = 0 AndAlso
                  fixedSet.Counters(0).Goal = 0 AndAlso fixedSet.Counters(0).StepValue = 1, "")

            Directory.CreateDirectory(outDir)
            Dim txtDir = Path.Combine(outDir, "txt-out")
            Dim written = CounterEngine.WriteTxtFiles(demo, txtDir)
            Check("txt出力ファイル数(個別2+まとめ1)", written.Count = 3, written.Count & "件")
            Dim oneTxt = File.ReadAllText(Path.Combine(txtDir, "死亡回数.txt"), Encoding.UTF8)
            Check("個別txt内容一致", oneTxt = "死亡回数: 37 / 100 (残り63)", oneTxt)
            Dim allTxt = File.ReadAllText(Path.Combine(txtDir, "counters.txt"), Encoding.UTF8)
            Check("まとめtxt内容一致",
                  allTxt = "死亡回数: 37 / 100 (残り63)" & vbLf & "周回数: 3 / 5 (残り2)", allTxt.Replace(vbLf, " / "))
            Check("ファイル名の禁止文字置換", CounterEngine.SafeFileName("勝/敗:数") = "勝_敗_数",
                  CounterEngine.SafeFileName("勝/敗:数"))

            Dim hk1 = CounterEngine.ParseHotkey("Ctrl+Shift+F9")
            Check("ホットキー Ctrl+Shift+F9",
                  hk1.IsValid AndAlso hk1.Modifiers = (CounterEngine.ModControl Or CounterEngine.ModShift) AndAlso
                  hk1.VirtualKey = &H78UI AndAlso hk1.Normalized = "Ctrl+Shift+F9", hk1.Normalized)
            Dim hk2 = CounterEngine.ParseHotkey("Alt+NumPad1")
            Check("ホットキー Alt+NumPad1",
                  hk2.IsValid AndAlso hk2.Modifiers = CounterEngine.ModAlt AndAlso hk2.VirtualKey = &H61UI, hk2.Normalized)
            Dim hk3 = CounterEngine.ParseHotkey("F10")
            Check("ホットキー F10単体", hk3.IsValid AndAlso hk3.Modifiers = 0UI AndAlso hk3.VirtualKey = &H79UI, hk3.Normalized)
            Dim hk4 = CounterEngine.ParseHotkey("win+ctrl+a")
            Check("ホットキー Win+Ctrl+A(小文字入力)",
                  hk4.IsValid AndAlso hk4.VirtualKey = CUInt(AscW("A"c)) AndAlso hk4.Normalized = "Win+Ctrl+A", hk4.Normalized)
            Check("ホットキー空文字はエラー", Not CounterEngine.ParseHotkey("").IsValid, "")
            Check("ホットキー修飾のみはエラー", Not CounterEngine.ParseHotkey("Ctrl+Shift").IsValid, "")
            Check("ホットキー未知キー名はエラー", Not CounterEngine.ParseHotkey("Ctrl+Banana").IsValid, "")
            Check("ホットキー2個はエラー", Not CounterEngine.ParseHotkey("Ctrl+A+B").IsValid, "")
            Check("ホットキー修飾重複はエラー", Not CounterEngine.ParseHotkey("Ctrl+Ctrl+F9").IsValid, "")
            Check("ホットキーF25はエラー(範囲外)", Not CounterEngine.ParseHotkey("F25").IsValid, "")

            Check("無料版は2個まで", CounterEngine.CanAddCounter(1, False) AndAlso
                  Not CounterEngine.CanAddCounter(2, False), "")
            ' 自社広告バナー: 項目検証
            Dim adItems = HouseAds.CommonItems()
            Check("自社広告: 共通項目が1件以上", adItems.Count >= 1, adItems.Count & "件")
            Check("自社広告: 全項目がhttpsで文面あり", HouseAds.Validate(adItems).Count = 0,
                  String.Join(";", HouseAds.Validate(adItems)))
            Check("自社広告: 空リストはエラー",
                  HouseAds.Validate(New List(Of HouseAdItem)()).Count = 1, "")
            Check("自社広告: http URLはエラー",
                  HouseAds.Validate(New List(Of HouseAdItem) From {
                      New HouseAdItem("x", "http://example.com/")}).Count = 1, "")
        Catch ex As Exception
            Check("例外なし", False, ex.Message)
        End Try

        _lines.Insert(0, "周回・死亡カウンター工房(無料版) selftest: " & _pass & "/" & (_pass + _fail) & " 合格")
        Try
            Directory.CreateDirectory(outDir)
            File.WriteAllLines(Path.Combine(outDir, "selftest-report.txt"), _lines, New UTF8Encoding(False))
        Catch
        End Try
        For Each line In _lines
            Console.WriteLine(line)
        Next
        Return If(_fail = 0, 0, 1)
    End Function
End Module
