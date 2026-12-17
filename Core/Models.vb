Imports System.Collections.Generic

' カウンター1個。Goal=0 は目標なし。Step は1以上。
Public Class CounterItem
    Public Property Name As String = ""
    Public Property Value As Integer
    Public Property Goal As Integer
    Public Property StepValue As Integer = 1
    Public Property HotkeyUp As String = ""
    Public Property HotkeyDown As String = ""
    Public Property HotkeyReset As String = ""

    Public ReadOnly Property IsGoalReached As Boolean
        Get
            Return Goal > 0 AndAlso Value >= Goal
        End Get
    End Property

    Public Function Clone() As CounterItem
        Return New CounterItem With {
            .Name = Name, .Value = Value, .Goal = Goal, .StepValue = StepValue,
            .HotkeyUp = HotkeyUp, .HotkeyDown = HotkeyDown, .HotkeyReset = HotkeyReset}
    End Function
End Class

' セッション履歴1件。
Public Class HistoryEntry
    Public Property Timestamp As DateTime
    Public Property CounterName As String = ""
    Public Property Action As String = ""
    Public Property BeforeValue As Integer
    Public Property AfterValue As Integer
End Class

' プリセット/プロファイル1件分。
Public Class CounterSet
    Public Property ProfileName As String = "既定"
    Public Property Counters As New List(Of CounterItem)()
    Public Property Template As String = "{name}: {value} / {goal}"
    Public Property AchievedTemplate As String = "{name}: {value} 達成!"
    Public Property OutputFolder As String = ""
End Class

' ホットキー解析結果。Modifiers は RegisterHotKey の fsModifiers 値。
Public Class HotkeySpec
    Public Property IsValid As Boolean
    Public Property ErrorMessage As String = ""
    Public Property Modifiers As UInteger
    Public Property VirtualKey As UInteger
    Public Property Normalized As String = ""
End Class
