@echo off
"%~dp0AutoPad.exe" --test-rumble
if errorlevel 1 (
  echo Test rumble failed! See %~dp0autopad.log
  pause
)
