@echo off
setlocal enabledelayedexpansion

echo ==========================================
echo       SyncPulse Standalone Build Script
echo ==========================================

:: Initialize compiler path variable
set "CSC_PATH="

:: Check 1: 64-bit .NET Framework 4.0+ path
if exist "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe" (
    set "CSC_PATH=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
)

:: Check 2: 32-bit .NET Framework 4.0+ path (if 64-bit not found)
if not defined CSC_PATH (
    if exist "C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe" (
        set "CSC_PATH=C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe"
    )
)

:: Check 3: PATH environment variable
if not defined CSC_PATH (
    where csc.exe >nul 2>nul
    if !errorlevel! equ 0 (
        set "CSC_PATH=csc.exe"
    )
)

if not defined CSC_PATH (
    echo [ERROR] C# Compiler csc.exe could not be found!
    echo Please ensure .NET Framework 4.0 or higher is installed.
    pause
    exit /b 1
)

echo Found C# compiler at: !CSC_PATH!
echo Compiling source code...

!CSC_PATH! /target:winexe /out:SyncPulse.exe /nologo src\Program.cs

if !errorlevel! equ 0 (
    echo.
    echo ==========================================
    echo BUILD SUCCESSFUL!
    echo Executable created: SyncPulse.exe
    echo ==========================================
) else (
    echo.
    echo [ERROR] Compilation failed!
    pause
    exit /b 1
)
