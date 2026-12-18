@echo off
rem Calls a script next to it, as the Google Cloud SDK helper does,
rem so it only works when started by its full path.
"%~dp0docker-credential-password.bat" %*
