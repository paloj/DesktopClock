# Build and test

- Use the repository-local .NET SDK host: `.tools\dotnet.exe`. Do not use the system `dotnet`; it may select an incompatible SDK.
- The app is monitored and run from `bin\Release\net10.0-windows\win-x64\DesktopClock.exe`. After changing app code, exit Desktop Clock and publish the self-contained, single-file app directly to that directory. Restart it afterwards:

  ```powershell
  & .tools\dotnet.exe publish DesktopClock.csproj -c Release --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -o bin\Release\net10.0-windows\win-x64
  if ($LASTEXITCODE -ne 0) { throw 'Standalone publish failed' }
  ```

- Do not use a plain Release `dotnet build` or `dotnet run`, including for the test project, with default output paths: it can overwrite the monitored standalone executable with a framework-dependent one. Build tests with the isolated artifacts path below. If a command overwrites the monitored executable, republish it using the command above.
- For dashboard regression tests, build and run the focused test runner:

  ```powershell
  & .tools\dotnet.exe build Tests\ClockTests.csproj -c Release --artifacts-path .tools\check
  if ($LASTEXITCODE -ne 0) { throw 'Test build failed' }
  & .tools\dotnet.exe .tools\check\bin\ClockTests\release_win-x64\ClockTests.dll --dashboard
  if ($LASTEXITCODE -ne 0) { throw 'Dashboard tests failed' }
  ```
