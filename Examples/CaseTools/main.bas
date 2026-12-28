Option Explicit

Private Sub source_Change()
    upper.Enabled = Len(source.Text) > 0
    lower.Enabled = upper.Enabled
    result.Text = ""
    If upper.Enabled Then
        status.Caption = "请选择转换方式"
    Else
        status.Caption = "等待输入"
    End If
End Sub

Private Function InputText() As String
    Dim s As String
    s = source.Text
    If trimSpaces.Value = vbChecked Then s = Trim$(s)
    InputText = s
End Function

Private Sub upper_Click()
    result.Text = UCase$(InputText())
    status.Caption = "已转为大写"
    result.SetFocus
End Sub

Private Sub lower_Click()
    result.Text = LCase$(InputText())
    status.Caption = "已转为小写"
    result.SetFocus
End Sub
