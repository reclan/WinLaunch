' Launch this workspace with a private Codex home and VS Code instance.
' The installed extensions are shared; settings and Codex data are isolated.
Option Explicit

Dim shell, files, root, workspace, codexHome, editorData, editor, extensions
Set shell = CreateObject("WScript.Shell")
Set files = CreateObject("Scripting.FileSystemObject")
root = files.GetParentFolderName(WScript.ScriptFullName)
workspace = files.BuildPath(root, "WinLaunch.code-workspace")
codexHome = files.BuildPath(root, ".codex-home")
editorData = shell.ExpandEnvironmentStrings("%LOCALAPPDATA%\WinLaunch\VSCodeUserData")
editor = shell.ExpandEnvironmentStrings("%LOCALAPPDATA%\Programs\Microsoft VS Code\Code.exe")
extensions = shell.ExpandEnvironmentStrings("%USERPROFILE%\.vscode\extensions")

If Not files.FileExists(editor) Then
    WScript.Echo "VS Code was not found: " & editor
    WScript.Quit 1
End If
If Not files.FileExists(workspace) Then
    WScript.Echo "Workspace was not found: " & workspace
    WScript.Quit 1
End If
If Not files.FolderExists(codexHome) Then files.CreateFolder codexHome
If Not files.FolderExists(files.GetParentFolderName(editorData)) Then
    files.CreateFolder files.GetParentFolderName(editorData)
End If
If Not files.FolderExists(editorData) Then files.CreateFolder editorData

shell.Environment("Process")("CODEX_HOME") = codexHome
shell.CurrentDirectory = root
' Separate user data prevents another VS Code instance overriding the environment.
shell.Run Quote(editor) & " --new-window --user-data-dir " & Quote(editorData) & _
    " --extensions-dir " & Quote(extensions) & " " & Quote(workspace), 1, False

Function Quote(value)
    Quote = Chr(34) & value & Chr(34)
End Function
