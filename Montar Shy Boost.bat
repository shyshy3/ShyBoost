@echo off
chcp 65001 >nul
title Montando o Shy Boost
cd /d "%~dp0"
taskkill /im "Shy Boost.exe" /f >nul 2>&1
echo Montando "Shy Boost.exe"...
call build.cmd "Shy Boost.exe"
if errorlevel 1 (
  echo.
  echo Deu erro ao montar. Tire um print desta janela e mande para o Claude.
  pause & exit /b 1
)
echo.
echo Pronto! O "Shy Boost.exe" foi criado nesta pasta.
pause
