' Windows starts this file only through Windows Script Host, so it is found in PATH before
' credHelpers/docker-credential-shadowed.bat but must not be picked as the credential helper.
WScript.Quit 1
