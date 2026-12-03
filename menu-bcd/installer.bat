@echo off
setlocal
title Installation du Menu BCD

set "ICI=%~dp0"
set "DEST=%LOCALAPPDATA%\MenuBCD"
set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"

echo.
echo  === Installation du Menu BCD ===
echo.

if not exist "%CSC%" goto pas_de_csc
if not exist "%ICI%MenuBCD.cs" goto pas_de_source

rem Arrete l'ancienne version si elle tourne
taskkill /im MenuBCD.exe /f >nul 2>&1

if not exist "%DEST%" mkdir "%DEST%"

echo  Compilation du programme sur cet ordinateur...
"%CSC%" /nologo /target:winexe /optimize+ /codepage:65001 /win32icon:"%ICI%MenuBCD.ico" /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll /out:"%DEST%\MenuBCD.exe" "%ICI%MenuBCD.cs"
if errorlevel 1 goto erreur_compilation

echo  Creation des raccourcis (demarrage automatique + bureau)...
powershell -NoProfile -ExecutionPolicy Bypass -Command "$w = New-Object -ComObject WScript.Shell; $s = $w.CreateShortcut([Environment]::GetFolderPath('Startup') + '\Menu BCD.lnk'); $s.TargetPath = '%DEST%\MenuBCD.exe'; $s.Arguments = '--demarrage'; $s.Save(); $s = $w.CreateShortcut([Environment]::GetFolderPath('Desktop') + '\Menu BCD.lnk'); $s.TargetPath = '%DEST%\MenuBCD.exe'; $s.Save()"

start "" "%DEST%\MenuBCD.exe" --demarrage

echo.
echo  Installation terminee.
echo.
echo  - Appuyez sur la touche Windows pour ouvrir le menu.
echo  - Pour avoir un bouton : clic droit sur l'icone "Menu BCD" du bureau,
echo    puis "Epingler a la barre des taches".
echo.
pause
exit /b 0

:pas_de_csc
echo  ERREUR : le .NET Framework 4 est introuvable sur cet ordinateur.
echo  Faites les mises a jour Windows puis relancez ce fichier.
pause
exit /b 1

:pas_de_source
echo  ERREUR : le fichier MenuBCD.cs doit etre dans le meme dossier que installer.bat.
pause
exit /b 1

:erreur_compilation
echo.
echo  ERREUR pendant la compilation (voir le message ci-dessus).
pause
exit /b 1
