@echo off
rem Liga o painel para testes no computador: banco local + site em http://localhost:3000.
rem Dois cliques neste arquivo. Para desligar, feche as duas janelas pretas que ele abre.
cd /d "%~dp0painel"
start "LaudoPC - banco (nao feche)" cmd /k npm run db:local
timeout /t 5 /nobreak >nul
start "LaudoPC - painel (nao feche)" cmd /k npm run dev
echo Abrindo o painel no navegador em alguns segundos...
timeout /t 10 /nobreak >nul
start "" http://localhost:3000
