# 智能磁驱信号发生器控制系统

基于 .NET 8 + WPF 的三通道信号发生器控制软件，通过串口通信驱动 FY8300 系列信号发生器，经功率放大器驱动三轴亥姆霍兹线圈产生精确磁场，用于磁性粒子操控。

## 技术栈

- **框架**: .NET 8, WPF (MVVM + CommunityToolkit.Mvvm)
- **DI**: Microsoft.Extensions.DependencyInjection
- **串口**: System.IO.Ports + Channel 异步队列
- **测试**: xUnit + FluentAssertions + Moq (86 用例)
- **UI**: 自定义深色主题

## 项目结构

```
MagneticDrive/
├── MagneticDrive.slnx
├── MagneticDrive.App/               # WPF 主程序
│   ├── Models/                      # 数据模型 (Axis/Device/Power/Comm/LicenseInfo/InductancePoint)
│   ├── Services/                    # 业务服务
│   │   ├── Interfaces/              # ISerialPort / IScpiProtocol / IConfiguration
│   │   ├── PhysicsService.cs        # Bp→Vpp/Vdc 物理换算
│   │   ├── ScpiCommandBuilder.cs    # FY8300 SCPI 命令生成
│   │   ├── ScpiProtocolService.cs   # 运动模式命令编排
│   │   ├── SerialPortService.cs     # Channel 异步串口
│   │   ├── ConfigurationService.cs  # XML 配置读写
│   │   ├── LicenseService.cs        # 软件授权（机器码+激活码）
│   │   └── ServiceRegistration.cs   # DI 注册
│   ├── ViewModels/                  # MVVM (Main + 7 运动模式 + Settings)
│   ├── Views/                       # XAML (MainWindow + 7 模式 + Settings + Activation)
│   └── Controls/                    # MotionIllustration 自定义控件
├── ../LicenseKeyGenerator/          # 独立授权码生成软件解决方案
│   └── LicenseKeyGenerator/         # WPF 页面项目，不引用主程序
├── MagneticDrive.Tests/             # 单元测试 (86 用例)
└── docs/                            # 技术文档
    ├── 核心架构文档.md
    ├── SCPI通信协议实现.md
    ├── 系统原理与物理计算.md
    ├── 运动模式原理详解.md
    ├── 运动模式实现参考.md
    ├── 测试方案.md
    └── 客户确认清单.md
```

## 构建与运行

```bash
dotnet build MagneticDrive/MagneticDrive.slnx
dotnet run --project MagneticDrive/MagneticDrive.App

# 授权码生成软件
dotnet run --project LicenseKeyGenerator/LicenseKeyGenerator/LicenseKeyGenerator.csproj
```

## 测试

```bash
dotnet test MagneticDrive/MagneticDrive.Tests
```

## 7 种运动模式

| 模式 | 说明 | 通道 |
|------|------|------|
| 旋转运动 | 两通道正弦 + 90°相位差 → 圆极化旋转磁场 | 2 |
| 滚动运动 | 同上，选定轴参与旋转场合成 → 表面滚动 | 2 |
| 锥形摆动 | 旋转磁场 + 轴向直流偏置 → 锥面轨迹 | 3 |
| 正弦摆动 | 单通道正弦 → 直线往复 | 1 |
| 螺旋运动 | 与旋转等价（依赖微粒几何形状推进） | 2 |
| 定向对齐 | 三通道直流 → 任意方向恒定磁场矢量 | 3 |
| 实时驱动 | 6 方向按钮即时切换旋转磁场 | 2 |

## 核心功能

- **动态电感补偿** — 电感-频率表（0~50Hz），线性插值替代固定电感
- **参数回读** — 18 个 SCPI 读取命令，实时获取设备状态，并按通道增益回显功放侧 `Vpp`
- **输入安全校验** — 超限主动拒绝，弹窗警告
- **锥形偏置上限显示** — 锥形摆动按偏置轴 `线圈常数 × 最大电流` 显示 `Bdc` 最大允许值
- **导航安全保护** — 切换模式前自动关闭所有通道输出
- **软件授权** — 机器码+激活码，启动校验

## 配置文件

运行目录下的 `settings.xml`，含线圈/功放/串口参数 + 电感补偿表 + 刷新频率。

首次运行无配置文件时，进入参数设置界面手动配置。
