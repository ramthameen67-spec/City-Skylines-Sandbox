@echo off
rem First: set UNITY=C:\path\to\Unity.exe
"%UNITY%" -batchmode -quit -projectPath "%~dp0.." -buildTarget Android -executeMethod BuildApk.Build -logFile build.log
