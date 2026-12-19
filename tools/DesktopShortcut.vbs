Option Explicit
Dim shell, fso, folder, exe, name, path, link
Set shell = CreateObject("WScript.Shell")
Set fso = CreateObject("Scripting.FileSystemObject")
folder = fso.GetParentFolderName(WScript.ScriptFullName)
name = "星港启动器"
exe = fso.BuildPath(folder, name & ".exe")
If Not fso.FileExists(exe) Then
    MsgBox "请先完整解压 ZIP，把此工具与星港启动器.exe 放在同一文件夹。", vbExclamation, name
    WScript.Quit 1
End If
path = fso.BuildPath(shell.SpecialFolders("Desktop"), name & ".lnk")
Set link = shell.CreateShortcut(path)
If fso.FileExists(path) Then
    If StrComp(link.TargetPath, exe, vbTextCompare) = 0 Then
        MsgBox "桌面上已有此快捷方式。", vbInformation, name
        WScript.Quit 0
    End If
    If MsgBox("桌面已有同名快捷方式。要将它改为指向以下文件吗？" & vbCrLf & exe, vbYesNo + vbQuestion + vbDefaultButton2, name) <> vbYes Then WScript.Quit 0
End If
link.TargetPath = exe
link.WorkingDirectory = folder
link.Description = name
link.IconLocation = exe & ",0"
link.Save
MsgBox "桌面快捷方式已创建。请将程序保留在当前目录。", vbInformation, name
