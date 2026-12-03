@echo off
title Desinstallation du Menu BCD
echo.
echo  === Desinstallation du Menu BCD ===
echo.
taskkill /im MenuBCD.exe /f >nul 2>&1
powershell -NoProfile -ExecutionPolicy Bypass -Command "Remove-Item -Force -ErrorAction SilentlyContinue ([Environment]::GetFolderPath('Startup') + '\Menu BCD.lnk'), ([Environment]::GetFolderPath('Desktop') + '\Menu BCD.lnk')"
rmdir /s /q "%LOCALAPPDATA%\MenuBCD" >nul 2>&1
echo  Le Menu BCD a ete supprime.
echo  Si vous l'aviez epingle, retirez l'icone de la barre des taches
echo  (clic droit puis "Detacher de la barre des taches").
echo.
pause
