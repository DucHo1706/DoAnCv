@echo off
chcp 65001 >nul
setlocal EnableExtensions

set "ROOT_DIR=%~dp0"
set "PYTHON_DIR=%ROOT_DIR%Python"
set "BACKEND_DIR=%ROOT_DIR%RecruitmentBackend\RecruitmentBackend"
set "FRONTEND_DIR=%ROOT_DIR%ai-recruitment-frontend"

echo ============================================================
echo   RecruitInsightAI - Khoi dong cuc bo - Local Dev
echo ============================================================
echo   - Python AI : http://localhost:8000  - Docs: /docs
echo   - Backend   : http://localhost:5286  - Swagger: /swagger
echo   - Frontend  : http://localhost:5173
echo ============================================================
echo.

REM --- 1. Khoi dong Python AI (FastAPI :8000) ---
set "PY_EXE="
if exist "%PYTHON_DIR%\venv\Scripts\python.exe" (
    set "PY_EXE=%PYTHON_DIR%\venv\Scripts\python.exe"
    goto :start_python
)
if exist "%PYTHON_DIR%\.venv\Scripts\python.exe" (
    set "PY_EXE=%PYTHON_DIR%\.venv\Scripts\python.exe"
    goto :start_python
)
python --version >nul 2>nul
if not errorlevel 1 (
    set "PY_EXE=python"
    goto :start_python
)
py -3 --version >nul 2>nul
if not errorlevel 1 (
    set "PY_EXE=py -3"
    goto :start_python
)
echo [CANH BAO] May chua cai Python 3.10+ - chi co phim tat Microsoft Store.
echo            De chay Python AI cuc bo, cai Python 3.10+ roi chay:
echo            cd Python ^&^& python -m venv venv ^&^& venv\Scripts\pip install -r requirements.txt
echo            Bo qua Python AI Service...
echo.
goto :check_backend

:start_python
echo [1/3] Dang khoi dong Python AI Service - port 8000...
if "%PY_EXE%"=="py -3" (
    start "RecruitInsightAI - Python AI :8000" /D "%PYTHON_DIR%" cmd /k py -3 -m uvicorn main:app --host 127.0.0.1 --port 8000 --reload
) else (
    start "RecruitInsightAI - Python AI :8000" /D "%PYTHON_DIR%" cmd /k ""%PY_EXE%" -m uvicorn main:app --host 127.0.0.1 --port 8000 --reload"
)

:check_backend
REM --- 2. Khoi dong Backend (.NET 8 :5286) ---
where dotnet >nul 2>nul
if errorlevel 1 (
    echo [CANH BAO] Khong tim thay dotnet CLI trong PATH. Bo qua Backend.
    goto :check_frontend
)
echo [2/3] Dang khoi dong Backend .NET - port 5286...
REM Cho phep net8.0 chay tren ASP.NET Core Runtime moi hon da cai san tren may (vd: .NET 10 x64)
start "RecruitInsightAI - Backend .NET :5286" /D "%BACKEND_DIR%" cmd /k "set "DOTNET_ROLL_FORWARD=Major" && dotnet run --launch-profile http"

:check_frontend
REM --- 3. Khoi dong Frontend (Vite :5173) ---
where npm >nul 2>nul
if errorlevel 1 (
    echo [CANH BAO] Khong tim thay npm trong PATH. Bo qua Frontend.
    goto :done
)
echo [3/3] Dang khoi dong Frontend Vite - port 5173...
start "RecruitInsightAI - Frontend Vite :5173" /D "%FRONTEND_DIR%" cmd /k npm run dev

:done
echo.
echo Da gui lenh khoi dong cac dich vu trong cac cua so rieng biet.
echo Doi vai giay roi mo trinh duyet tai: http://localhost:5173
echo Dong cac cua so hoac bam Ctrl+C trong tung cua so de dung.
echo.
pause
