@echo off
"%~dp0AutoPad.exe" --probe-rumble
if errorlevel 1 (
  echo Probe rumble failed! See %~dp0autopad.log
  pause
)
