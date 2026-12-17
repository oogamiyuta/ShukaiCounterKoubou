Imports System.Collections.Generic

' デモ表示・selftest用のダミーデータ。
Public Module TestDataFactory
    Public Function DemoSet() As CounterSet
        Dim s As New CounterSet With {
            .ProfileName = "デモ配信",
            .Template = "{name}: {value} / {goal} (残り{remaining})",
            .AchievedTemplate = "{name}: {value} 達成!",
            .OutputFolder = ""}
        s.Counters.Add(New CounterItem With {
            .Name = "死亡回数", .Value = 37, .Goal = 100, .StepValue = 1,
            .HotkeyUp = "Ctrl+Shift+F9", .HotkeyDown = "Ctrl+Shift+F10", .HotkeyReset = "Ctrl+Shift+F11"})
        s.Counters.Add(New CounterItem With {
            .Name = "周回数", .Value = 3, .Goal = 5, .StepValue = 1,
            .HotkeyUp = "Ctrl+Shift+F7", .HotkeyDown = "Ctrl+Shift+F8", .HotkeyReset = ""})
        Return s
    End Function

    Public Function DemoHistory() As List(Of HistoryEntry)
        Dim list As New List(Of HistoryEntry)()
        list.Add(New HistoryEntry With {.Timestamp = DateTime.Now.AddMinutes(-12),
            .CounterName = "死亡回数", .Action = "加算", .BeforeValue = 36, .AfterValue = 37})
        list.Add(New HistoryEntry With {.Timestamp = DateTime.Now.AddMinutes(-5),
            .CounterName = "周回数", .Action = "加算", .BeforeValue = 2, .AfterValue = 3})
        Return list
    End Function
End Module
