# 轻量级离线授权机制具体方案（Codex 开发版）

适用项目：三轴磁环境闭环控制系统  
技术栈：.NET 8 + WPF + MVVM  
目标：防止软件被客户直接复制到其他电脑使用；客户换电脑时，需要重新向厂家申请激活码。

---

## 1. 授权目标

本项目不做复杂联网授权、不接服务器、不做商业级加密系统。

授权目标很简单：

```text
同一套软件只能在已激活电脑上使用。
客户更换电脑后，原激活码失效，需要重新获取激活码。
```

本方案采用：

```text
轻量级离线机器码授权
```

---

## 2. 整体流程

```text
软件启动
  ↓
检查本地 license.dat
  ↓
如果授权有效 → 进入主界面
  ↓
如果未授权/授权无效 → 进入激活页面
  ↓
激活页面显示本机设备码
  ↓
客户复制设备码并发送给软件公司
  ↓
软件公司使用授权工具根据设备码生成激活码
  ↓
客户输入激活码
  ↓
软件本地校验激活码
  ↓
校验通过 → 保存 license.dat → 进入主界面
```

---

## 3. 页面设计

新增页面：

```text
ActivationView.xaml
ActivationViewModel.cs
```

页面内容：

```text
软件未激活

本机设备码：
MSS-8F2A-91C3-B7D0-22AA

请将设备码发送给软件供应商获取激活码。

[复制设备码]

请输入激活码：
LIC-____-____-____-____

[激活]    [退出]
```

页面要求：

- 设备码只读显示；
- 提供“复制设备码”按钮；
- 提供激活码输入框；
- 激活失败时显示错误提示；
- 激活成功后保存授权文件；
- 授权成功后进入主页面；
- 不允许未授权用户进入主控制页面。

---

## 4. 设备码生成规则

设备码由本机信息生成。

优先使用：

```text
Windows MachineGuid + 系统盘硬盘序列号
```

如果硬盘序列号读取失败，则降级为：

```text
Windows MachineGuid
```

生成流程：

```text
MachineGuid + DiskSerial + ProductName
        ↓
SHA256
        ↓
取前 16 或 24 位
        ↓
格式化为 MSS-XXXX-XXXX-XXXX-XXXX
```

示例：

```text
MSS-8F2A-91C3-B7D0-22AA
```

说明：

- `MSS` 表示 Magnetic Shielding System；
- 设备码不直接暴露原始硬件信息；
- 只显示哈希后的简短字符串；
- 换电脑后设备码会变化。

---

## 5. 激活码生成规则

激活码由设备码和公司固定密钥生成。

生成流程：

```text
设备码 + 公司固定密钥
        ↓
SHA256
        ↓
取前 16 或 24 位
        ↓
格式化为 LIC-XXXX-XXXX-XXXX-XXXX
```

示例：

```text
设备码：MSS-8F2A-91C3-B7D0-22AA
公司密钥：Lizpace2026@Magnetic
激活码：LIC-29A1-C03F-7B88-91E2
```

注意：

```text
不能只校验激活码格式。
必须根据当前设备码重新计算激活码，再和用户输入的激活码比较。
```

---

## 6. 本地授权文件

授权成功后保存本地文件：

```text
C:\ProgramData\Lizpace\MagneticShieldingSystem\license.dat
```

文件内容使用 JSON 即可：

```json
{
  "MachineCode": "MSS-8F2A-91C3-B7D0-22AA",
  "LicenseCode": "LIC-29A1-C03F-7B88-91E2",
  "ActivatedAt": "2026-05-22 14:30:00"
}
```

说明：

- 不建议保存到程序安装目录，避免权限问题；
- 使用 `ProgramData` 更适合工业软件；
- 当前阶段不需要加密 license.dat；
- 后续如果需要，可再对 license.dat 做简单 Base64 或 AES 加密。

---

## 7. 启动校验逻辑

软件每次启动时执行授权校验：

```text
1. 读取当前电脑设备码；
2. 检查 license.dat 是否存在；
3. 如果不存在，显示激活页面；
4. 如果存在，读取 MachineCode 和 LicenseCode；
5. 判断 license.dat 中的 MachineCode 是否等于当前设备码；
6. 根据当前设备码重新计算理论激活码；
7. 判断理论激活码是否等于 license.dat 中的 LicenseCode；
8. 如果一致，进入主界面；
9. 如果不一致，显示激活页面。
```

伪代码：

```csharp
if (licenseService.IsActivated())
{
    CurrentView = new MainPageViewModel();
}
else
{
    CurrentView = new ActivationViewModel();
}
```

---

## 8. 需要新增的目录和文件

建议放在：

```text
MagneticShieldingSystem/src/MagneticShieldingSystem.Wpf
```

如果项目已拆分为 Core / Infrastructure，则推荐：

```text
MagneticShieldingSystem.Infrastructure
├─ Licensing
│  ├─ ILicenseService.cs
│  ├─ LicenseService.cs
│  ├─ MachineCodeService.cs
│  ├─ LicenseInfo.cs
│  └─ LicenseCodeGenerator.cs
```

WPF 页面放在：

```text
MagneticShieldingSystem.Wpf
├─ Views
│  └─ ActivationView.xaml
├─ ViewModels
│  └─ ActivationViewModel.cs
```

如果目前还没有拆分项目，也可以先放在 WPF 项目内：

```text
Services/Licensing
Views
ViewModels
Models
```

---

## 9. 核心接口设计

### 9.1 ILicenseService

```csharp
public interface ILicenseService
{
    string GetMachineCode();

    bool IsActivated();

    bool ValidateLicenseCode(string licenseCode);

    void Activate(string licenseCode);

    LicenseInfo? LoadLicense();
}
```

### 9.2 LicenseInfo

```csharp
public class LicenseInfo
{
    public string MachineCode { get; set; } = string.Empty;
    public string LicenseCode { get; set; } = string.Empty;
    public DateTime ActivatedAt { get; set; }
}
```

---

## 10. C# 实现参考

### 10.1 获取 MachineGuid

```csharp
using Microsoft.Win32;

public static string GetMachineGuid()
{
    using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Cryptography");
    return key?.GetValue("MachineGuid")?.ToString() ?? string.Empty;
}
```

---

### 10.2 获取硬盘序列号

需要 NuGet：

```xml
<PackageReference Include="System.Management" Version="9.0.0" />
```

代码：

```csharp
using System.Management;

public static string GetDiskSerial()
{
    try
    {
        using var searcher = new ManagementObjectSearcher(
            "SELECT SerialNumber FROM Win32_PhysicalMedia");

        foreach (ManagementObject disk in searcher.Get())
        {
            var serial = disk["SerialNumber"]?.ToString()?.Trim();
            if (!string.IsNullOrWhiteSpace(serial))
            {
                return serial;
            }
        }
    }
    catch
    {
        // 读取失败时降级，只使用 MachineGuid
    }

    return string.Empty;
}
```

---

### 10.3 SHA256 工具方法

```csharp
using System.Security.Cryptography;
using System.Text;

public static string Sha256(string input)
{
    var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
    return Convert.ToHexString(bytes);
}
```

---

### 10.4 格式化授权码

```csharp
public static string FormatCode(string prefix, string value)
{
    var groups = Enumerable.Range(0, value.Length / 4)
        .Select(i => value.Substring(i * 4, 4));

    return $"{prefix}-{string.Join("-", groups)}";
}
```

---

### 10.5 生成设备码

```csharp
public static string GenerateMachineCode()
{
    var machineGuid = GetMachineGuid();
    var diskSerial = GetDiskSerial();

    var raw = $"{machineGuid}|{diskSerial}|MagneticShieldingSystem";
    var hash = Sha256(raw);

    return FormatCode("MSS", hash[..16]);
}
```

---

### 10.6 生成激活码

```csharp
private const string SecretKey = "Lizpace2026@Magnetic";

public static string GenerateLicenseCode(string machineCode)
{
    var raw = $"{machineCode}|{SecretKey}";
    var hash = Sha256(raw);

    return FormatCode("LIC", hash[..16]);
}
```

---

### 10.7 校验激活码

```csharp
public static bool ValidateLicenseCode(string machineCode, string inputLicenseCode)
{
    var expected = GenerateLicenseCode(machineCode);

    return string.Equals(
        expected,
        inputLicenseCode?.Trim(),
        StringComparison.OrdinalIgnoreCase);
}
```

---

### 10.8 保存授权文件

```csharp
using System.Text.Json;

public static string LicenseFilePath =>
    Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
        "Lizpace",
        "MagneticShieldingSystem",
        "license.dat");

public static void SaveLicense(LicenseInfo info)
{
    var dir = Path.GetDirectoryName(LicenseFilePath)!;
    Directory.CreateDirectory(dir);

    var json = JsonSerializer.Serialize(info, new JsonSerializerOptions
    {
        WriteIndented = true
    });

    File.WriteAllText(LicenseFilePath, json);
}
```

---

## 11. 激活页面 ViewModel 逻辑

`ActivationViewModel` 至少包含：

```text
MachineCode
InputLicenseCode
ErrorMessage
ActivateCommand
CopyMachineCodeCommand
ExitCommand
```

逻辑：

```text
1. 页面加载时显示 MachineCode；
2. 用户点击复制，复制 MachineCode 到剪贴板；
3. 用户输入 LicenseCode；
4. 点击激活；
5. 调用 LicenseService.ValidateLicenseCode；
6. 成功则保存 license.dat；
7. 切换到主页面；
8. 失败显示错误提示。
```

---

## 12. 厂家授权工具

后续可单独做一个简单控制台工具或 WPF 小工具：

```text
LicenseGeneratorTool
```

功能：

```text
输入客户设备码
点击生成
输出激活码
```

生成逻辑必须和主程序一致：

```text
设备码 + 公司固定密钥 → SHA256 → LIC-XXXX-XXXX-XXXX-XXXX
```

注意：

```text
厂家授权工具不要发给客户。
```

---

## 13. 安全说明

本方案属于轻量授权，不是商业级强加密。

可以防止：

```text
客户直接复制软件到另一台电脑使用。
普通用户随意换电脑使用。
```

不能完全防止：

```text
专业破解、反编译、修改程序绕过授权。
```

但对于本项目：

```text
工业上位机软件 + 指定客户使用 + 换电脑重新激活
```

该方案已经足够。

---

## 14. Codex 执行提示词

可以直接复制给 Codex：

```text
请实现一个轻量级离线授权机制，不要做复杂联网授权系统。

项目结构约定：
- Codex 根目录是 ThreeAxisMagneticEnvironmentClosedLoopControlSystem
- 实际代码目录是 MagneticShieldingSystem
- 不要在外层根目录创建 .sln、.csproj 或源码文件

授权目标：
防止软件被客户直接复制到其他电脑使用。客户换电脑时，需要重新把设备码发给厂家获取激活码。

实现要求：

1. 软件启动时先检查授权状态。
2. 如果未授权，显示 ActivationView 激活页面。
3. 激活页面显示本机设备码，并提供“复制设备码”按钮。
4. 设备码生成规则：
   - 读取 Windows MachineGuid
   - 读取系统盘硬盘序列号，如果读取失败允许只用 MachineGuid
   - 拼接后做 SHA256
   - 取前 16 位
   - 格式化为 MSS-XXXX-XXXX-XXXX-XXXX

5. 激活码生成规则：
   - 使用设备码 + 固定公司密钥进行 SHA256
   - 固定公司密钥先写在 LicenseService 内部常量中
   - 取前 16 位
   - 格式化为 LIC-XXXX-XXXX-XXXX-XXXX

6. 用户输入激活码后，软件本地重新计算一次激活码。
7. 如果输入激活码等于计算结果，则授权成功。
8. 授权成功后保存 license.dat 到：
   C:\ProgramData\Lizpace\MagneticShieldingSystem\license.dat

9. license.dat 保存内容：
   - MachineCode
   - LicenseCode
   - ActivatedAt

10. 每次启动时校验：
   - 当前机器码是否等于 license.dat 里的 MachineCode
   - 当前机器码计算出的激活码是否等于 license.dat 里的 LicenseCode

11. 校验通过进入主界面。
12. 校验失败显示激活页面。
13. 授权逻辑封装在 LicenseService，不要写在 ViewModel 里。
14. 页面使用 ActivationView 和 ActivationViewModel。
15. 不要把授权逻辑写在 MainWindow.xaml.cs。
16. 当前阶段不需要联网授权，不需要服务器，不需要数据库。
17. 每次修改后运行 dotnet build。
```

---

## 15. 第一阶段验收标准

完成后应满足：

```text
1. 未授权时启动软件显示激活页面；
2. 激活页面能显示设备码；
3. 点击复制按钮能复制设备码；
4. 输入错误激活码提示失败；
5. 输入正确激活码后保存 license.dat；
6. 再次启动软件直接进入主页面；
7. 删除 license.dat 后重新进入激活页面；
8. 换电脑后原 license.dat 无效；
9. dotnet build 无错误。
```
