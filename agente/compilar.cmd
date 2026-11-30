@echo off
rem Compila o LaudoPC e copia o .exe para agente\dist (a pasta que vai no pendrive).
rem Pode dar dois cliques neste arquivo ou rodar "agente\compilar.cmd" no terminal.
cd /d "%~dp0LaudoPC"
"%USERPROFILE%\.dotnet\dotnet.exe" build -c Release -nologo -v q
if errorlevel 1 (
  echo.
  echo ERRO na compilacao. Veja as mensagens acima.
  pause
  exit /b 1
)
if not exist "..\dist" mkdir "..\dist"
copy /y "bin\Release\net462\LaudoPC.exe" "..\dist\" >nul
if errorlevel 1 (
  echo.
  echo O LaudoPC esta aberto: feche o programa e rode este arquivo de novo.
  echo A pasta dist continua com a versao ANTIGA.
  pause
  exit /b 1
)
copy /y "bin\Release\net462\LaudoPC.exe.config" "..\dist\" >nul
echo.
echo Pronto: agente\dist\LaudoPC.exe
echo Lembre de copiar o LaudoPC.exe para o pendrive tambem.
pause
