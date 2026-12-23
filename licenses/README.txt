第三方元件授權 / Third-party components
=======================================

PdfQuestionSplitter 本身以 MIT License 授權（見上一層的 LICENSE.txt）。
發布的壓縮檔另外包含下列元件，各依其授權條款提供，授權全文在本資料夾。

PdfQuestionSplitter itself is MIT licensed (see LICENSE.txt in the parent folder).
The release archives also contain the components below, each under its own terms.

元件 Component                                   版本 Version         授權 License        檔案 File
------------------------------------------------------------------------------------------------------------
Microsoft.NETCore.App.Runtime (.NET)             10.0.16              MIT (1)             dotnet-LICENSE.txt, dotnet-THIRD-PARTY-NOTICES.txt
Microsoft.Windows.SDK.NET.Ref (Windows only)     10.0.19041.87        Windows SDK (2)     CsWinRT-LICENSE.txt
Avalonia                                         12.2.2               MIT                 Avalonia-LICENSE.txt, Avalonia-NOTICE.txt
Avalonia.Angle.Windows.Natives (Windows only)    2.1.27548.20260419   BSD-3-Clause        ANGLE-LICENSE.txt
SkiaSharp                                        3.119.4              MIT, BSD, others    SkiaSharp-HarfBuzzSharp-*.txt
HarfBuzzSharp                                    8.3.1.3              MIT, others         SkiaSharp-HarfBuzzSharp-*.txt
MicroCom.Runtime                                 0.11.7               MIT                 MicroCom-LICENSE.txt
PDFtoImage                                       5.2.1                MIT                 PDFtoImage-LICENSE.txt
Tmds.DBus.Protocol                               0.94.1               MIT                 Tmds.DBus-LICENSE.txt
bblanchon.PDFium                                 147.0.7690           MIT (packaging)     pdfium-binaries-LICENSE.txt
PDFium and the libraries it bundles              147.0.7690           Apache-2.0, BSD...  PDFium-LICENSES.txt
LibreOffice                                      26.8.4               MPL-2.0, others (3) LibreOffice-MPL-2.0.txt

(1) Windows 版的 coreclr.dll 與 Microsoft.DiaSymReader.Native.amd64.dll 依 .NET Library License 提供：
    On Windows, these two files are provided under the .NET Library License:
    https://dotnet.microsoft.com/dotnet_library_license.htm
    說明 / Details: https://github.com/dotnet/core/blob/main/license-information-windows.md

(2) Microsoft.Windows.SDK.NET.dll 依 Windows SDK License 提供；WinRT.Runtime.dll 來自 C#/WinRT（MIT）：
    Microsoft.Windows.SDK.NET.dll is provided under the Windows SDK License; WinRT.Runtime.dll is from C#/WinRT (MIT):
    https://learn.microsoft.com/legal/windows-sdk/license

(3) LibreOffice 由 The Document Foundation 提供，以 MPL-2.0 為主，其他元件的授權見所附的 LICENSE.html 與 NOTICE
    （Windows：LibreOffice 資料夾；macOS：App 內的 Contents/Resources/LibreOffice.app/Contents/Resources）。
    macOS 版未經修改；Windows 版只移除轉檔用不到的檔案（語言、字典、說明、圖示、更新程式等），並附上安裝檔中的
    Visual C++ 執行階段與字型，程式檔案沒有修改。原始碼可從下列網址取得：
    LibreOffice is provided by The Document Foundation, mainly under MPL-2.0; see the included LICENSE.html and NOTICE
    for its other components. The macOS copy is unmodified. The Windows copy only has unneeded files removed, plus the
    Visual C++ runtime and fonts from its installer; no program file is modified. Source code:
    https://download.documentfoundation.org/libreoffice/src/26.8.4/
    本程式與 The Document Foundation 沒有關係，也未經其認可。
    This app is not affiliated with or endorsed by The Document Foundation.

使用 Windows 版即表示同意上述 Microsoft 條款適用於這些檔案。
By using the Windows version you agree that these Microsoft terms apply to those files.

Portions of this software are copyright (c) The FreeType Project (https://freetype.org). All rights reserved.
This software is based in part on the work of the Independent JPEG Group.
