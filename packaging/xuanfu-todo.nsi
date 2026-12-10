; 悬浮待办安装包。默认装到当前用户的 LocalAppData，不进 Program Files。
; 升级时不覆盖已经存在的 data\todos.json 和 data\settings.json。
Unicode true

!include "MUI2.nsh"

!ifndef STAGE
  !error "请用 makensis /DSTAGE=... /DOUT=... 调用"
!endif
!ifndef OUT
  !error "请指定 /DOUT=安装包输出路径"
!endif

Name "悬浮待办"
OutFile "${OUT}"
InstallDir "$LOCALAPPDATA\悬浮待办"
InstallDirRegKey HKCU "Software\XuanfuTodo" "InstallDir"
RequestExecutionLevel user
ShowInstDetails show

!define MUI_ABORTWARNING
!define MUI_WELCOMEPAGE_TITLE "安装悬浮待办"
!define MUI_WELCOMEPAGE_TEXT "悬浮待办会装到当前用户目录，默认是：$\r$\n$LOCALAPPDATA\悬浮待办$\r$\n$\r$\n不会装进 Program Files。待办保存在程序旁边的 data 文件夹。$\r$\n再次安装升级时，不会覆盖已经有的待办和设置。"
!define MUI_FINISHPAGE_RUN "$INSTDIR\XuanfuTodo.exe"
!define MUI_FINISHPAGE_RUN_TEXT "立即打开悬浮待办"

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH

!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES

!insertmacro MUI_LANGUAGE "SimpChinese"

Section "安装"
  SetOutPath "$INSTDIR"
  SetOverwrite on
  File "${STAGE}/XuanfuTodo.exe"
  File "${STAGE}/AGENT.md"
  File "${STAGE}/README.txt"

  SetOutPath "$INSTDIR\data"
  SetOverwrite off
  File "${STAGE}/data/todos.json"
  File "${STAGE}/data/settings.json"
  SetOverwrite on

  WriteUninstaller "$INSTDIR\Uninstall.exe"
  WriteRegStr HKCU "Software\XuanfuTodo" "InstallDir" "$INSTDIR"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\XuanfuTodo" "DisplayName" "悬浮待办"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\XuanfuTodo" "UninstallString" "$\"$INSTDIR\Uninstall.exe$\""
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\XuanfuTodo" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\XuanfuTodo" "DisplayVersion" "0.1.2"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\XuanfuTodo" "Publisher" "TANLANGE"
  WriteRegDWORD HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\XuanfuTodo" "NoModify" 1
  WriteRegDWORD HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\XuanfuTodo" "NoRepair" 1

  CreateDirectory "$SMPROGRAMS\悬浮待办"
  CreateShortcut "$SMPROGRAMS\悬浮待办\悬浮待办.lnk" "$INSTDIR\XuanfuTodo.exe"
  CreateShortcut "$SMPROGRAMS\悬浮待办\卸载悬浮待办.lnk" "$INSTDIR\Uninstall.exe"
  CreateShortcut "$DESKTOP\悬浮待办.lnk" "$INSTDIR\XuanfuTodo.exe"
SectionEnd

Section "Uninstall"
  Delete "$INSTDIR\XuanfuTodo.exe"
  Delete "$INSTDIR\AGENT.md"
  Delete "$INSTDIR\README.txt"
  Delete "$INSTDIR\Uninstall.exe"
  ; data\todos.json 和 data\settings.json 留给用户，不删除。
  RMDir "$INSTDIR\data"
  RMDir "$INSTDIR"
  Delete "$SMPROGRAMS\悬浮待办\悬浮待办.lnk"
  Delete "$SMPROGRAMS\悬浮待办\卸载悬浮待办.lnk"
  RMDir "$SMPROGRAMS\悬浮待办"
  Delete "$DESKTOP\悬浮待办.lnk"
  DeleteRegKey HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\XuanfuTodo"
  DeleteRegKey HKCU "Software\XuanfuTodo"
SectionEnd
