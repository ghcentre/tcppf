cd ..\src\Tcppf

dotnet clean || goto error
dotnet publish -c Release --sc -r linux-x64 || goto error

cd .\bin\Release\net10.0\linux-x64\publish
del appsettings*.json
7z a -mx9 -mmt16 linux-x64.7z

exit /b 0

:error
echo Operation failed
exit /b 1