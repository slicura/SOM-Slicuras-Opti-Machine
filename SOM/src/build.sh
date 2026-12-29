F=/c/Windows/Microsoft.NET/Framework64/v4.0.30319; W=$F/WPF
cd /c/Users/nedim/AppData/Local/Programs/SOM && "$F/csc.exe" -nologo -target:winexe -platform:x64 -optimize -codepage:65001 -win32manifest:'C:\Users\nedim\AppData\Local\Programs\SOM\src\app.manifest' -out:SOM.exe \
 -r:"$W/PresentationFramework.dll" -r:"$W/PresentationCore.dll" -r:"$W/WindowsBase.dll" -r:"$W/UIAutomationClient.dll" -r:"$W/UIAutomationTypes.dll" \
 -r:"$F/System.Xaml.dll" -r:System.Core.dll -r:System.Xml.dll -r:System.ServiceProcess.dll \
 -r:'C:\Users\nedim\AppData\Local\Programs\SOM\LibreHardwareMonitorLib.dll' \
 'C:\Users\nedim\AppData\Local\Programs\SOM\src\SOM.cs' 'C:\Users\nedim\AppData\Local\Programs\SOM\src\SOM.Engines.cs' 'C:\Users\nedim\AppData\Local\Programs\SOM\src\SOM.Disk.cs' 'C:\Users\nedim\AppData\Local\Programs\SOM\src\SOM.Startup.cs' 'C:\Users\nedim\AppData\Local\Programs\SOM\src\SOM.Dodatno.cs' 'C:\Users\nedim\AppData\Local\Programs\SOM\src\SOM.Alati.cs'
