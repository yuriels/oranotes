Unicode true
!include MUI2.nsh
!include LogicLib.nsh
!include FileFunc.nsh
!include Sections.nsh
!include version.nsh
!ifndef APP_REGKEY
!define APP_REGKEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\Oranotes"
!endif
!ifndef LINK_NAME
!define LINK_NAME "OraNotes"
!endif
!ifndef APP_MUTEX
!define APP_MUTEX "Local\Oranotes.SingleInstance"
!endif
!ifndef SETUP_OUTPUT
!define SETUP_OUTPUT "..\dist\oranotes-${APP_VERSION}-setup.exe"
!endif
Name "OraNotes ${APP_VERSION}"
OutFile "${SETUP_OUTPUT}"
InstallDir "$LOCALAPPDATA\Programs\Oranotes"
InstallDirRegKey HKCU "${APP_REGKEY}" "InstallLocation"
RequestExecutionLevel user
ManifestDPIAware true
SetCompressor /SOLID lzma
SetOverwrite on
AllowSkipFiles off
BrandingText "OraNotes · 随手留住灵感"
VIProductVersion "${APP_FILEVERSION}"
VIAddVersionKey "ProductName" "OraNotes"
VIAddVersionKey "ProductVersion" "${APP_VERSION}"
VIAddVersionKey "FileVersion" "${APP_FILEVERSION}"
VIAddVersionKey "FileDescription" "OraNotes 安装程序"
VIAddVersionKey "CompanyName" "Yuriel"
VIAddVersionKey "LegalCopyright" "Copyright (C) 2026 Yuriel"
!define MUI_ICON "..\assets\oranotes.ico"
!define MUI_UNICON "..\assets\oranotes.ico"
!define MUI_WELCOMEFINISHPAGE_BITMAP "..\assets\brand\installer-welcome.bmp"
!define MUI_UNWELCOMEFINISHPAGE_BITMAP "..\assets\brand\installer-welcome.bmp"
!define MUI_HEADERIMAGE
!define MUI_HEADERIMAGE_RIGHT
!define MUI_HEADERIMAGE_BITMAP "..\assets\brand\installer-header.bmp"
!define MUI_TEXTCOLOR "21253B"
!define MUI_ABORTWARNING
!define MUI_WELCOMEPAGE_TITLE "欢迎使用 OraNotes"
!define MUI_WELCOMEPAGE_TEXT "轻巧、安静的桌面记录空间。$\r$\n$\r$\n全新标识、交互动效、删除撤销与文本导出。$\r$\n$\r$\n仅为当前用户安装，无需管理员权限。升级保留随记与设置。$\r$\n$\r$\n继续前，请保存编辑内容，并从托盘菜单退出 OraNotes。"
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_COMPONENTS
!define MUI_DIRECTORYPAGE_TEXT_TOP "选择程序目录。覆盖升级请使用原目录；随记数据位于 AppData，不在此目录中。"
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_TITLE "OraNotes 已准备就绪"
!define MUI_FINISHPAGE_TEXT "安装完成，已有数据与设置予以保留。$\r$\n$\r$\nCtrl+Shift+Z：撤销最近一次删除$\r$\nCtrl+Shift+E：导出当前列表"
!define MUI_FINISHPAGE_RUN "$INSTDIR\OraNotes.exe"
!define MUI_FINISHPAGE_RUN_TEXT "启动 OraNotes"
!define MUI_FINISHPAGE_RUN_NOTCHECKED
!insertmacro MUI_PAGE_FINISH
!define MUI_UNCONFIRMPAGE_TEXT_TOP "移除程序与快捷方式，保留 %APPDATA%\Oranotes 中的随记、剪贴历史和设置。$\r$\n请先保存编辑内容并从托盘退出程序。"
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_UNPAGE_FINISH
!insertmacro MUI_LANGUAGE SimpChinese
Var OldDir
Var DesktopChoice

!macro RequireClosed PREFIX
Function ${PREFIX}RequireClosed
  retry:
  System::Call 'kernel32::OpenMutexW(i 0x100000, i 0, w "${APP_MUTEX}") p.r0'
  ${If} $0 != 0
    System::Call 'kernel32::CloseHandle(p r0)'
    Goto busy
  ${EndIf}
  IfFileExists "$INSTDIR\OraNotes.exe" 0 done
  System::Call 'kernel32::CreateFileW(w "$INSTDIR\OraNotes.exe", i 0x40000000, i 0, p 0, i 3, i 0x80, p 0) p.r0'
  ${If} $0 == -1
    Goto busy
  ${EndIf}
  System::Call 'kernel32::CloseHandle(p r0)'
  Goto done
  busy:
  IfSilent failure
  MessageBox MB_RETRYCANCEL|MB_ICONINFORMATION "OraNotes 正在运行或文件不可写。请保存内容，从托盘退出后点击重试。" IDRETRY retry
  failure:
  SetErrorLevel 2
  Abort
  done:
FunctionEnd
!macroend
!insertmacro RequireClosed ""
!insertmacro RequireClosed "un."

Section "OraNotes 程序（必选）" Main
  SectionIn RO
  SetShellVarContext current
  ReadRegStr $OldDir HKCU "${APP_REGKEY}" "InstallLocation"
  ${If} $OldDir != ""
  ${AndIf} $OldDir != $INSTDIR
    MessageBox MB_OK|MB_ICONEXCLAMATION "已有安装位于 $OldDir。请使用原目录升级，或先卸载后更换目录。" /SD IDOK
    SetErrorLevel 3
    Abort
  ${EndIf}
  Call RequireClosed
  InitPluginsDir
  SetOutPath "$PLUGINSDIR\payload"
  File "..\dist\OraNotes.exe"
  SetOutPath "$INSTDIR"
  ClearErrors
  CopyFiles /SILENT "$PLUGINSDIR\payload\OraNotes.exe" "$INSTDIR\.oranotes-new.exe"
  IfErrors failed
  IfFileExists "$INSTDIR\OraNotes.exe" 0 commit
  IfFileExists "$INSTDIR\.oranotes-old.exe" failed
  Rename "$INSTDIR\OraNotes.exe" "$INSTDIR\.oranotes-old.exe"
  IfErrors failed
  commit:
  ClearErrors
  Rename "$INSTDIR\.oranotes-new.exe" "$INSTDIR\OraNotes.exe"
  IfErrors rollback
  File "..\docs\使用说明.txt"
  File /oname=更新说明.md "..\docs\细节优化说明.md"
  SetOutPath "$INSTDIR\licenses"
  File "..\dist\licenses\Inter-OFL.txt"
  File "..\dist\licenses\JetBrainsMono-OFL.txt"
  SetOutPath "$INSTDIR"
  ClearErrors
  WriteUninstaller "$INSTDIR\uninstall.exe"
  IfErrors registration_failed
  ClearErrors
  CreateDirectory "$SMPROGRAMS\${LINK_NAME}"
  CreateShortcut "$SMPROGRAMS\${LINK_NAME}\${LINK_NAME}.lnk" "$INSTDIR\OraNotes.exe"
  CreateShortcut "$SMPROGRAMS\${LINK_NAME}\使用说明.lnk" "$INSTDIR\使用说明.txt"
  CreateShortcut "$SMPROGRAMS\${LINK_NAME}\卸载 ${LINK_NAME}.lnk" "$INSTDIR\uninstall.exe"
  WriteRegStr HKCU "${APP_REGKEY}" "DisplayName" "OraNotes"
  WriteRegStr HKCU "${APP_REGKEY}" "DisplayVersion" "${APP_VERSION}"
  WriteRegStr HKCU "${APP_REGKEY}" "Publisher" "Yuriel"
  WriteRegStr HKCU "${APP_REGKEY}" "DisplayIcon" '"$INSTDIR\OraNotes.exe",0'
  WriteRegStr HKCU "${APP_REGKEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${APP_REGKEY}" "UninstallString" '"$INSTDIR\uninstall.exe"'
  WriteRegStr HKCU "${APP_REGKEY}" "QuietUninstallString" '"$INSTDIR\uninstall.exe" /S'
  WriteRegDWORD HKCU "${APP_REGKEY}" "NoModify" 1
  WriteRegDWORD HKCU "${APP_REGKEY}" "NoRepair" 1
  IfErrors registration_failed
  ${GetSize} "$INSTDIR" "/S=0K" $0 $1 $2
  WriteRegDWORD HKCU "${APP_REGKEY}" "EstimatedSize" $0
  Delete "$INSTDIR\.oranotes-old.exe"
  Goto done
  registration_failed:
  IfFileExists "$INSTDIR\.oranotes-old.exe" 0 report_failure
  Delete "$INSTDIR\OraNotes.exe"
  Rename "$INSTDIR\.oranotes-old.exe" "$INSTDIR\OraNotes.exe"
  report_failure:
  MessageBox MB_OK|MB_ICONSTOP "无法创建当前用户快捷方式或卸载注册信息。程序文件已写入，请检查权限后重新安装。" /SD IDOK
  SetErrorLevel 5
  Abort
  rollback:
  Rename "$INSTDIR\.oranotes-old.exe" "$INSTDIR\OraNotes.exe"
  failed:
  Delete "$INSTDIR\.oranotes-new.exe"
  MessageBox MB_OK|MB_ICONSTOP "程序替换失败，旧版已保留。请检查目录权限、空间或 .oranotes-old.exe 备份后重试。" /SD IDOK
  SetErrorLevel 4
  Abort
  done:
SectionEnd
Section "创建桌面快捷方式" Desktop
  ClearErrors
  CreateShortcut "$DESKTOP\${LINK_NAME}.lnk" "$INSTDIR\OraNotes.exe"
  WriteRegDWORD HKCU "${APP_REGKEY}" "DesktopShortcut" 1
  IfErrors desktop_failed
  Goto desktop_done
  desktop_failed:
  MessageBox MB_OK|MB_ICONEXCLAMATION "程序已安装，但桌面快捷方式创建失败。请从开始菜单启动，或检查桌面目录权限。" /SD IDOK
  SetErrorLevel 5
  Abort
  desktop_done:
SectionEnd
Function .onInit
  SetShellVarContext current
  ClearErrors
  ReadRegDWORD $DesktopChoice HKCU "${APP_REGKEY}" "DesktopShortcut"
  IfErrors done
  ${If} $DesktopChoice == 0
    !insertmacro UnselectSection ${Desktop}
  ${EndIf}
  done:
FunctionEnd
Function .onInstSuccess
  ${IfNot} ${SectionIsSelected} ${Desktop}
    Delete "$DESKTOP\${LINK_NAME}.lnk"
    WriteRegDWORD HKCU "${APP_REGKEY}" "DesktopShortcut" 0
  ${EndIf}
FunctionEnd
!insertmacro MUI_FUNCTION_DESCRIPTION_BEGIN
  !insertmacro MUI_DESCRIPTION_TEXT ${Main} "最新程序、说明与字体授权文件。升级保留用户数据。"
  !insertmacro MUI_DESCRIPTION_TEXT ${Desktop} "在当前用户桌面创建入口；不勾选时仍可从开始菜单启动。"
!insertmacro MUI_FUNCTION_DESCRIPTION_END
Section "Uninstall"
  SetShellVarContext current
  Call un.RequireClosed
  ClearErrors
  Delete "$INSTDIR\OraNotes.exe"
  IfErrors failed
  Delete "$DESKTOP\${LINK_NAME}.lnk"
  Delete "$SMPROGRAMS\${LINK_NAME}\${LINK_NAME}.lnk"
  Delete "$SMPROGRAMS\${LINK_NAME}\使用说明.lnk"
  Delete "$SMPROGRAMS\${LINK_NAME}\卸载 ${LINK_NAME}.lnk"
  RMDir "$SMPROGRAMS\${LINK_NAME}"
  Delete "$INSTDIR\使用说明.txt"
  Delete "$INSTDIR\更新说明.md"
  Delete "$INSTDIR\licenses\Inter-OFL.txt"
  Delete "$INSTDIR\licenses\JetBrainsMono-OFL.txt"
  RMDir "$INSTDIR\licenses"
  Delete "$INSTDIR\uninstall.exe"
  RMDir "$INSTDIR"
  ReadRegStr $0 HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "Oranotes"
  ${If} $0 == '"$INSTDIR\OraNotes.exe" --autostart'
    DeleteRegValue HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "Oranotes"
  ${EndIf}
  ReadRegStr $0 HKCU "${APP_REGKEY}" "InstallLocation"
  ${If} $0 == $INSTDIR
    ClearErrors
    DeleteRegKey HKCU "${APP_REGKEY}"
    IfErrors metadata_failed
  ${EndIf}
  Goto done
  metadata_failed:
  MessageBox MB_OK|MB_ICONEXCLAMATION "程序文件已移除，但卸载注册信息未能删除。请检查当前用户注册表权限。" /SD IDOK
  SetErrorLevel 5
  Abort
  failed:
  MessageBox MB_OK|MB_ICONSTOP "程序仍被占用或不可删除。请退出 OraNotes 后重试卸载。" /SD IDOK
  SetErrorLevel 2
  Abort
  done:
SectionEnd
