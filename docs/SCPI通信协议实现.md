# SCPI 通信协议实现文档

> 本文档以 FY8300 系列信号发生器通信协议（Rev1.2）为基准，列出所有协议命令及其在当前代码中的实现状态。
> 协议参考文件：`FY8300系列上位机协议模板-V1.0.md`

---

## 一、协议基础参数

| 参数 | 值 | 代码位置 |
|------|-----|---------|
| 通信方式 | 串口（RS-232/USB 转串口） | `SerialPortService` |
| 波特率 | 115200 bps（固定） | `CommunicationParameters.BaudRate` |
| 数据位 | 8 | `CommunicationParameters.DataBits` |
| 停止位 | 1 | `CommunicationParameters.StopBits` |
| 校验位 | None | `CommunicationParameters.Parity` |
| 命令终止符 | `\n` (0x0a) | `SerialPort._port.NewLine = "\n"` |
| 下位机响应 | 返回 `0x0a`（仅写入命令） | FY8300 为纯单向写入 |
| 频率单位 | μHz（微赫兹） | — |

---

## 二、通道命令前缀对照

| 通道 | 写入前缀 | 读取前缀 | 对应轴 |
|------|---------|---------|--------|
| CH1 | WM* | RM* | X 轴 |
| CH2 | WF* | RF* | Y 轴 |
| CH3 | TF* | RT* | Z 轴 |

**代码实现**：`ScpiCommandBuilder` 通过 `channel` 参数（1/2/3）自动选择对应前缀，参见各方法 `switch` 分支。

---

## 三、已实现命令（写入）

### 3.1 频率设置

| 协议命令 | 代码方法 | 格式 | 实现状态 |
|----------|---------|------|---------|
| WMF (CH1) | `ScpiCommandBuilder.SetFrequency(1, f)` | `WMFxxxxxxxxx` | ✅ |
| WFF (CH2) | `ScpiCommandBuilder.SetFrequency(2, f)` | `WFFxxxxxxxxx` | ✅ |
| TFF (CH3) | `ScpiCommandBuilder.SetFrequency(3, f)` | `TFFxxxxxxxxx` | ✅ |

**已确认**：代码使用 **9 位**微赫兹（`"D9"` 格式），协议文档虽有笔误写为"14位"，但所有示例均为 9 位（如 `WMF100000000` = 100 Hz），实际硬件接受 9 位，代码实现正确。频率范围 0~999.999999 Hz。

**代码位置**：`ScpiCommandBuilder.cs:28-38`
```csharp
long microHz = (long)Math.Round(frequencyHz * 1e6, MidpointRounding.AwayFromZero);
if (microHz < 0 || microHz > 999999999)
    throw new ArgumentOutOfRangeException(nameof(frequencyHz), "频率超出范围 (0 ~ 999.999999 Hz)");
return prefix + microHz.ToString("D9");
```

### 3.2 幅值设置

| 协议命令 | 代码方法 | 格式 | 实现状态 |
|----------|---------|------|---------|
| WMA (CH1) | `ScpiCommandBuilder.SetAmplitude(1, v)` | `WMAxx.xxx` | ✅ |
| WFA (CH2) | `ScpiCommandBuilder.SetAmplitude(2, v)` | `WFAxx.xxx` | ✅ |
| TFA (CH3) | `ScpiCommandBuilder.SetAmplitude(3, v)` | `TFAxx.xxx` | ✅ |

**代码位置**：`ScpiCommandBuilder.cs:48-56`，使用 `"F3"` 格式保留 3 位小数。

### 3.3 偏置设置

| 协议命令 | 代码方法 | 格式 | 实现状态 |
|----------|---------|------|---------|
| WMO (CH1) | `ScpiCommandBuilder.SetOffset(1, v)` | `WMO xx.xxx` | ✅ |
| WFO (CH2) | `ScpiCommandBuilder.SetOffset(2, v)` | `WFO xx.xxx` | ✅ |
| TFO (CH3) | `ScpiCommandBuilder.SetOffset(3, v)` | `TFO xx.xxx` | ✅ |

**代码位置**：`ScpiCommandBuilder.cs:66-74`，偏置命令前缀与数值之间有空格分隔（协议要求）。

### 3.4 波形设置

| 协议命令 | 代码方法 | 实现状态 |
|----------|---------|---------|
| WMW (CH1) | `ScpiCommandBuilder.SetWaveform(1, code)` | ✅ |
| WFW (CH2) | `ScpiCommandBuilder.SetWaveform(2, code)` | ✅ |
| TFW (CH3) | `ScpiCommandBuilder.SetWaveform(3, code)` | ✅ |

**波形代码常量**（`ScpiCommandBuilder.cs`）：

| 常量 | 代码值 | 含义 | 使用场景 |
|------|--------|------|---------|
| `WaveformSine` | 0 | 正弦波 | 旋转、滚动、正弦摆动、螺旋 |
| `WaveformDcOffset` | 5 | 直流偏置 | 锥形偏置轴 (Y/Z)、定向对齐 (Y/Z) |
| `WaveformDc` | 6 | 纯直流 | 锥形偏置轴 (X)、定向对齐 (X) |

**通道不对称问题**（`ScpiProtocolService`）：

| 模式 | 通道1 (X) 波形 | 通道2 (Y) 波形 | 通道3 (Z) 波形 |
|------|-------------|-------------|-------------|
| 锥形摆动-X轴 | `WaveformDc`(6) | `WaveformSine`(0) | `WaveformSine`(0) |
| 锥形摆动-Y轴 | `WaveformSine`(0) | `WaveformDcOffset`(5) | `WaveformSine`(0) |
| 锥形摆动-Z轴 | `WaveformSine`(0) | `WaveformSine`(0) | `WaveformDc`(6) |
| 定向对齐 | `WaveformDc`(6) | `WaveformDcOffset`(5) | `WaveformDc`(6) |

> ✅ **已确认并修复**：三个通道的直流波形代码均按 FY8300 协议正确设置。
> 
> FY8300 协议各通道波形代码映射：
> - CH1: 5=可调脉冲波, **6=直流波** → 直流用 6 ✅
> - CH2: **5=直流波**, 6=三角波 → 直流用 5 ✅
> - CH3: 5=可调脉冲波, **6=直流波** → **原代码误用 5，已修正为 6** ✅

### 3.5 相位设置

| 协议命令 | 代码方法 | 格式 | 实现状态 |
|----------|---------|------|---------|
| WMP (CH1) | `ScpiCommandBuilder.SetPhase(1, deg)` | `WMPxxx.x` | ✅ |
| WFP (CH2) | `ScpiCommandBuilder.SetPhase(2, deg)` | `WFPxxx.x` | ✅ |
| TFP (CH3) | `ScpiCommandBuilder.SetPhase(3, deg)` | `TFPxxx.x` | ✅ |

**代码位置**：`ScpiCommandBuilder.cs:83-91`，Phase 按协议保留 1 位小数。

**相位使用逻辑**（`ScpiProtocolService.SetQuadraturePhaseAsync`）：
- 正向旋转：第一个通道 `ΦA`，第二个通道 `90° + ΦB`
- 反向旋转：第一个通道 `90° + ΦA`，第二个通道 `ΦB`
- `ΦA/ΦB` 来自 Excel 公式 `DEGREES(ATAN(XL / R_total))`，用于补偿各轴线圈阻抗相位。

### 3.6 输出开关

| 协议命令 | 代码方法 | 格式 | 实现状态 |
|----------|---------|------|---------|
| WMN (CH1) | `ScpiCommandBuilder.SetOutput(1, on)` | `WMN1`/`WMN0` | ✅ |
| WFN (CH2) | `ScpiCommandBuilder.SetOutput(2, on)` | `WFN1`/`WFN0` | ✅ |
| TFN (CH3) | `ScpiCommandBuilder.SetOutput(3, on)` | `TFN1`/`TFN0` | ✅ |

**代码位置**：`ScpiCommandBuilder.cs:100-108`，1=开启，0=关闭。

---

## 四、未实现命令

### 4.1 读取命令（18 个，已实现基础回读）

| CH1 | CH2 | CH3 | 功能 |
|-----|-----|-----|------|
| RMW | RFW | RTW | 读取当前波形 |
| RMF | RFF | RTF | 读取当前频率 |
| RMA | RFA | RTA | 读取当前幅值 |
| RMO | RFO | RTO | 读取当前偏置 |
| RMP | RFP | RTP | 读取当前相位 |
| RMN | RFN | RTN | 读取输出状态 |

> 当前已在 `ScpiCommandBuilder`、`ScpiProtocolService.ReadChannelAsync` 和各运动模式 UI 中接入 CH1/CH2/CH3 回读；`SerialPortService.QueryAsync` 与后台写入循环已统一串口 IO 互斥。
> 界面显示的 `Vpp=...Vpp` 是根据回读幅值和对应通道功放增益计算得到的功放侧峰峰值，不对应额外 SCPI 读取命令。

### 4.2 波形参数扩展命令（4 个）

| CH1 | CH2 | CH3 | 功能 | 说明 |
|-----|-----|-----|------|------|
| WMD | WFD | TFD | 占空比 | 方波/脉冲波占空比控制 |
| WMS | — | — | 脉冲时长 | CH1 专用脉冲时长 (ns) |

### 4.3 调制命令（15 个，全部未实现）

| 命令 | 功能 |
|------|------|
| WPF / RPF | CH1 调制功能开关 / 读取 |
| WPM / RPM | CH1 调制模式 / 读取 |
| WFK / RFK | FSK 第二频率 / 读取 |
| WPN / RPN | 触发脉冲数 / 读取 |
| WPO | 产生手动触发源 |
| WPR / RPR | AM 调制率 / 读取 |
| WFM / RFM | FM 调制频偏 / 读取 |
| WPP / RPP | PM 调制相位偏移 / 读取 |

### 4.4 测量命令（11 个，全部未实现）

| 命令 | 功能 |
|------|------|
| WCC | 测量输入耦合方式 |
| WCZ | 计数清零 |
| WCP | 测量暂停 |
| WCG / RCG | 测量闸门时间 / 读取 |
| RCF | 读取外部测量频率 |
| RCC | 读取外部计数值 |
| RCT | 读取外部计数周期 |
| RC+ | 读取正脉冲宽度 |
| RC- | 读取负脉冲宽度 |
| RCD | 读取外部信号占空比 |

### 4.5 扫描命令（7 个，全部未实现）

| 命令 | 功能 |
|------|------|
| SOB | 扫描对象 |
| SST | 扫描起始数据 |
| SEN | 扫描结束数据 |
| STI | 扫描时间 |
| SMO | 扫描模式 |
| SBE | 扫描启停 |
| SXY | 扫描信源 |

### 4.6 系统命令（14 个，全部未实现）

| 命令 | 功能 |
|------|------|
| USN | 存储参数到指定区域 |
| ULN | 加载存储参数 |
| USA / RSA | 增加同步类型 / 读取 |
| USD | 取消同步类型 |
| UBZ / RBZ | 蜂鸣音开关 / 读取 |
| UMS / RMS | 级联主机/从机模式 / 读取 |
| UUL / RUL | 本机级联状态 / 读取 |
| UID | 读取本机 ID 号 |
| UMO | 读取本机型号 |

### 4.7 按钮模拟命令（20 个，全部未实现）

KEY01 ~ KEY20（模拟物理按键：WAVE/MEAS/SWEEP/MOD/SYNC/SYS/MORE/CH1/CH2/F1-F5/LEFT/RIGHT/OK/UP/DOWN）

---

## 五、设备检测（Ping）

| 项目 | 代码行为 | 协议定义 |
|------|---------|---------|
| `PingAsync` | 发送 `UID\n` 查询命令，有响应返回 true | FY8300 协议 Rev1.2 第 5 页支持 `UID`（读设备ID）和 `UMO`（读型号） |
| 检测逻辑 | `QueryAsync("UID")`，非空响应 → 设备在线 | ✅ 已实现真正的设备在线检测 |

**代码位置**：`ScpiProtocolService.cs:PingAsync`、`ScpiCommandBuilder.cs:ReadId()`

---

## 六、ScpiCommandBuilder 完整 API 参考

| 静态方法 | 参数 | 返回示例 | 使用场景 |
|----------|------|---------|---------|
| `SetFrequency(ch, f)` | channel 1-3, frequencyHz double | `"WMF001000000"` | 所有交流模式 |
| `SetAmplitude(ch, v)` | channel 1-3, amplitudeV double | `"WMA1.234"` | 所有模式 |
| `SetOffset(ch, v)` | channel 1-3, offsetV double | `"WMO 1.500"` | 锥形/定向模式 |
| `SetWaveform(ch, code)` | channel 1-3, waveformCode int | `"WMW0"` | 所有模式初始化 |
| `SetPhase(ch, deg)` | channel 1-3, phaseDegrees int | `"WMP90.0"` | 旋转/锥形模式 |
| `SetOutput(ch, on)` | channel 1-3, on bool | `"WMN1"` / `"WMN0"` | 所有模式启停 |

**异常行为**：
- `SetFrequency`：频率超出 `[0, 999.999999]` Hz 或 channel 无效 → `ArgumentOutOfRangeException`
- `SetAmplitude`/`SetOffset`：channel 无效 → `ArgumentOutOfRangeException`
- `SetWaveform`/`SetPhase`/`SetOutput`：channel 无效 → `ArgumentOutOfRangeException`

---

## 七、ScpiProtocolService 完整 API 参考

| 接口方法 | 参数 | 发送命令数 | 说明 |
|----------|------|-----------|------|
| `SetRotation(axis, dir, f, ampA, ampB)` | 旋转轴、方向、频率、两通道幅值 | ~11 条 | 两通道旋转磁场 |
| `SetConicalSwing(axis, dir, f, offset, ampA, ampB)` | 偏置轴、方向、频率、偏置、两通道幅值 | ~15 条 | 三通道锥形摆动 |
| `SetShakingSwing(axis, f, amp)` | 摆动轴、频率、幅值 | ~7 条 | 单通道交变 |
| `SetDirectional(offsetX, offsetY, offsetZ)` | 三轴偏置电压 | ~9 条 | 三通道直流 |
| `TurnOffAll()` | 无 | 3 条 | 关闭三个通道 |
| `PingAsync()` | 无 | 0 条 | 仅检查 IsConnected |

---

## 八、实现优先级建议

| 优先级 | 类别 | 命令 | 说明 |
|--------|------|------|------|
| P0（当前） | 基础写入 + 设备检测 | WMF/WFF/TFF, WMA/WFA/TFA, WMO/WFO/TFO, WMW/WFW/TFW, WMP/WFP/TFP, WMN/WFN/TFN, UID, UMO | ✅ 已实现 |
| P1 | 读取回读 | RMW/RFW/RTW, RMF/RFF/RTF, RMA/RFA/RTA, RMO/RFO/RTO, RMP/RFP/RTP, RMN/RFN/RTN | 参数回读校验（18个读取命令） |
| P2 | 占空比 | WMD/WFD/TFD | 方波/脉冲波应用 |
| P3 | 调制/测量/扫描 | 各类高级命令 | 需客户确认是否需要 |

---

> **文档版本**：v1.0 | **基于代码**：MagneticDrive.Core/Services/ScpiCommandBuilder.cs, ScpiProtocolService.cs
> **协议基准**：FY8300系列上位机协议模板 Rev1.2
