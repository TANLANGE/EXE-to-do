; 悬浮待办安装包。默认装到当前用户的 LocalAppData，不进 Program Files。
; 升级时不覆盖已经存在的 data\todos.json 和 data\settings.json。
; 安装、升级、卸载时，如果 XuanfuTodo.exe 正在运行，先请它正常退出，不行再强制结束。
; 安装、升级完成后自动启动新程序（包括静默安装）。卸载后不启动。
Unicode true

!include "MUI2.nsh"
!include "LogicLib.nsh"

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

; 只认这个进程名，别的程序一律不动。
!define APP_EXE "XuanfuTodo.exe"
; 进程还在时最多等多少毫秒，让它正常退出。
!define GRACEFUL_WAIT_MS 10000
!define FORCE_WAIT_MS 5000

Var WasRunning      ; 安装前 XuanfuTodo.exe 是否在运行：1 / 0
Var AppStarted      ; 安装完成后是否已经自动启动：1 / 0
Var CloseFailed     ; 关闭失败：1
Var FoundPid
Var TargetPid
Var GracefulSent
Var SnapHandle
Var EntryBuf
Var ProcHandle
Var EnumHwnd
Var ClassName
Var ApiResult
Var CloseRounds

!define MUI_ABORTWARNING
!define MUI_WELCOMEPAGE_TITLE "安装悬浮待办"
!define MUI_WELCOMEPAGE_TEXT "悬浮待办会装到当前用户目录，默认是：$\r$\n$LOCALAPPDATA\悬浮待办$\r$\n$\r$\n不会装进 Program Files。待办保存在程序旁边的 data 文件夹。$\r$\n再次安装升级时，不会覆盖已经有的待办和设置。$\r$\n$\r$\n如果悬浮待办正在运行，安装程序会先让它正常退出（不行再结束它），装好后自动重新打开，不需要先手动退出。"
!define MUI_FINISHPAGE_RUN "$INSTDIR\XuanfuTodo.exe"
!define MUI_FINISHPAGE_RUN_TEXT "立即打开悬浮待办"
!define MUI_PAGE_CUSTOMFUNCTION_SHOW FinishShow

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH

!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES

!insertmacro MUI_LANGUAGE "SimpChinese"

; ---------- 关闭正在运行的悬浮待办 ----------
; 做法：
; 1. 用进程快照按进程名精确找到 XuanfuTodo.exe。
; 2. 正常退出：悬浮待办关掉窗口只会缩到托盘，所以不能发 WM_CLOSE。
;    Avalonia 在自己的隐藏消息窗口（类名以 AvaloniaMessageWindow 开头）收到
;    WM_QUERYENDSESSION(0x0011) 时，会走程序自己的关闭流程：先保存窗口位置，再正常退出。
;    用 FindWindowEx 逐个看顶层窗口，只对属于该进程、类名对得上的窗口发这个消息。
; 3. 等它退出，最多 GRACEFUL_WAIT_MS。还在就 TerminateProcess 强制结束这个进程，再等。
; 4. 仍然在，就记为失败，安装 / 卸载中止，不覆盖文件。

!macro CLOSE_CODE PREFIX
; 找一个正在运行的 XuanfuTodo.exe，PID 放进 $FoundPid，没有则为空。
Function ${PREFIX}FindOneApp
  Push $0
  Push $1
  Push $2
  Push $3
  Push $4
  StrCpy $FoundPid ""
  System::Call 'kernel32::CreateToolhelp32Snapshot(i 2, i 0) p .r0'
  StrCpy $SnapHandle $0
  ${If} $SnapHandle = -1
  ${OrIf} $SnapHandle = 0
    Goto find_done
  ${EndIf}
  ; 32 位安装程序里的 PROCESSENTRY32W：556 字节，PID 在偏移 8，进程名在偏移 36。
  System::Alloc 556
  Pop $EntryBuf
  System::Call '*$EntryBuf(i 556)'
  System::Call 'kernel32::Process32FirstW(p $SnapHandle, p $EntryBuf) i .r1'
  ${DoWhile} $1 <> 0
    IntOp $2 $EntryBuf + 8
    System::Call '*$2(i .r3)'
    IntOp $2 $EntryBuf + 36
    System::Call '*$2(&w260 .r4)'
    ${If} $4 == "${APP_EXE}"
    ${AndIf} $3 <> 0
      StrCpy $FoundPid $3
      ${ExitDo}
    ${EndIf}
    System::Call 'kernel32::Process32NextW(p $SnapHandle, p $EntryBuf) i .r1'
  ${Loop}
  System::Free $EntryBuf
  System::Call 'kernel32::CloseHandle(p $SnapHandle)'
find_done:
  Pop $4
  Pop $3
  Pop $2
  Pop $1
  Pop $0
FunctionEnd

; 对 $TargetPid 这个进程请求正常退出。
Function ${PREFIX}AskGracefulExit
  Push $0
  Push $1
  Push $2
  Push $3
  StrCpy $GracefulSent 0
  StrCpy $EnumHwnd 0
  ${Do}
    System::Call 'user32::FindWindowExW(p 0, p $EnumHwnd, p 0, p 0) p .r0'
    StrCpy $EnumHwnd $0
    ${If} $EnumHwnd = 0
      ${ExitDo}
    ${EndIf}
    System::Call 'user32::GetWindowThreadProcessId(p $EnumHwnd, *i .r1)'
    ${If} $1 = $TargetPid
      System::Call 'user32::GetClassNameW(p $EnumHwnd, w .r2, i ${NSIS_MAX_STRLEN}) i .r3'
      StrCpy $ClassName $2 21
      ${If} $ClassName == "AvaloniaMessageWindow"
        ; SMTO_ABORTIFHUNG = 2，最多等 8 秒
        System::Call 'user32::SendMessageTimeoutW(p $EnumHwnd, i 0x11, p 0, p 0, i 2, i 8000, *p .r3) p .r0'
        StrCpy $GracefulSent 1
        DetailPrint "已请正在运行的悬浮待办正常退出。"
      ${EndIf}
    ${EndIf}
  ${Loop}
  Pop $3
  Pop $2
  Pop $1
  Pop $0
FunctionEnd

; 等 $ProcHandle 对应的进程结束，最多 $1 毫秒。结束了 $ApiResult = 1，否则 0。
Function ${PREFIX}WaitProcess
  Push $0
  System::Call 'kernel32::WaitForSingleObject(p $ProcHandle, i r1) i .r0'
  ${If} $0 = 0
    StrCpy $ApiResult 1
  ${Else}
    StrCpy $ApiResult 0
  ${EndIf}
  Pop $0
FunctionEnd

; 关闭所有正在运行的 XuanfuTodo.exe。开始前有在运行则 $WasRunning = 1。失败则 $CloseFailed = 1。
Function ${PREFIX}CloseRunningApp
  Push $0
  Push $1
  StrCpy $CloseFailed 0
  StrCpy $CloseRounds 0
  ${Do}
    Call ${PREFIX}FindOneApp
    ${If} $FoundPid == ""
      ${ExitDo}
    ${EndIf}
    StrCpy $WasRunning 1
    IntOp $CloseRounds $CloseRounds + 1
    ${If} $CloseRounds > 20
      StrCpy $CloseFailed 1
      ${ExitDo}
    ${EndIf}
    StrCpy $TargetPid $FoundPid
    ; SYNCHRONIZE | PROCESS_TERMINATE | PROCESS_QUERY_LIMITED_INFORMATION
    System::Call 'kernel32::OpenProcess(i 0x101001, i 0, i $TargetPid) p .r0'
    StrCpy $ProcHandle $0
    ${If} $ProcHandle = 0
      ; 打不开：可能刚好自己退出了。再查一次，还在就失败。
      Sleep 500
      Call ${PREFIX}FindOneApp
      ${If} $FoundPid == $TargetPid
        StrCpy $CloseFailed 1
        ${ExitDo}
      ${EndIf}
      ${Continue}
    ${EndIf}

    Call ${PREFIX}AskGracefulExit
    ${If} $GracefulSent = 1
      StrCpy $1 ${GRACEFUL_WAIT_MS}
    ${Else}
      ; 没找到它的消息窗口（例如刚启动或正在弹提示框），只稍等一下。
      StrCpy $1 1500
    ${EndIf}
    Call ${PREFIX}WaitProcess
    ${If} $ApiResult = 0
      DetailPrint "悬浮待办没有正常退出，结束这个进程。"
      System::Call 'kernel32::TerminateProcess(p $ProcHandle, i 0) i .r0'
      StrCpy $1 ${FORCE_WAIT_MS}
      Call ${PREFIX}WaitProcess
      ${If} $ApiResult = 0
        StrCpy $CloseFailed 1
      ${EndIf}
    ${EndIf}
    System::Call 'kernel32::CloseHandle(p $ProcHandle)'
    ${If} $CloseFailed = 1
      ${ExitDo}
    ${EndIf}
  ${Loop}
  Pop $1
  Pop $0
FunctionEnd
!macroend

!insertmacro CLOSE_CODE ""
!insertmacro CLOSE_CODE "un."

Function .onInit
  StrCpy $WasRunning 0
  StrCpy $AppStarted 0
FunctionEnd

Function FinishShow
  ; 已经自动启动过，就不要在点「完成」时再开一次。
  ${If} $AppStarted = 1
    SendMessage $mui.FinishPage.Run ${BM_SETCHECK} ${BST_UNCHECKED} 0
  ${EndIf}
FunctionEnd

Section "安装"
  DetailPrint "检查悬浮待办是否正在运行……"
  Call CloseRunningApp
  ${If} $CloseFailed = 1
    ${IfNot} ${Silent}
      MessageBox MB_OK|MB_ICONSTOP "悬浮待办正在运行，但没能关闭它。请从托盘菜单选择「退出」，然后再运行安装包。$\r$\n没有改动任何文件。"
    ${EndIf}
    SetErrorLevel 2
    Abort
  ${EndIf}
  ${If} $WasRunning = 1
    DetailPrint "正在运行的悬浮待办已关闭。"
  ${EndIf}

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
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\XuanfuTodo" "DisplayVersion" "0.1.6"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\XuanfuTodo" "Publisher" "TANLANGE"
  WriteRegDWORD HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\XuanfuTodo" "NoModify" 1
  WriteRegDWORD HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\XuanfuTodo" "NoRepair" 1

  CreateDirectory "$SMPROGRAMS\悬浮待办"
  CreateShortcut "$SMPROGRAMS\悬浮待办\悬浮待办.lnk" "$INSTDIR\XuanfuTodo.exe"
  CreateShortcut "$SMPROGRAMS\悬浮待办\卸载悬浮待办.lnk" "$INSTDIR\Uninstall.exe"
  CreateShortcut "$DESKTOP\悬浮待办.lnk" "$INSTDIR\XuanfuTodo.exe"

  ; 装完后自动启动：
  ; - 安装前它在运行：重新打开（普通安装和静默安装都一样）。
  ; - 静默安装：没有「完成」页，所以总是启动。
  ; - 普通安装且安装前没在运行：和以前一样，由「完成」页上的「立即打开悬浮待办」决定。
  ${If} $WasRunning = 1
  ${OrIf} ${Silent}
    SetOutPath "$INSTDIR"
    DetailPrint "启动悬浮待办……"
    Exec '"$INSTDIR\${APP_EXE}"'
    StrCpy $AppStarted 1
  ${EndIf}
SectionEnd

Section "Uninstall"
  DetailPrint "检查悬浮待办是否正在运行……"
  Call un.CloseRunningApp
  ${If} $CloseFailed = 1
    ${IfNot} ${Silent}
      MessageBox MB_OK|MB_ICONSTOP "悬浮待办正在运行，但没能关闭它。请从托盘菜单选择「退出」，然后再卸载。$\r$\n没有删除任何文件。"
    ${EndIf}
    SetErrorLevel 2
    Abort
  ${EndIf}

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
  ; 卸载后不重新启动。
SectionEnd
