# 智能磁驱信号发生器系统：客户公式修正建议与 Codex 提示词

> 适用仓库：`lihe804/IntelligentMagneticDriveSignalGeneratorSystem`  
> 适用项目：`.NET 8 + WPF + MVVM`，主程序目录 `MagneticDrive/MagneticDrive.App`  
> 依据文件：客户问题清单 + 更新后的 `三维交流线圈磁场计算表(1).xlsx`  
> 注意：不要直接改远端代码。请在本地工作区建立分支后执行。

---

## 一、我对当前代码的判断

当前项目整体结构是对的，已经有 `PhysicsService`、`ScpiProtocolService`、`ConfigurationService`、`MotionModeViewModel`、`RealTimeViewModel`、`MotionIllustration` 等关键模块，适合直接小步修正，不需要重写。

但是客户这次要求集中在 **公式单位、峰值/峰峰值、最大频率、相位、输入限制、动画区分、通道高亮**。这些不是单纯 UI 问题，而是计算链路问题。

优先级排序：

1. **最高优先级：电感单位统一**
   - 更新后的 Excel 表头明确写的是 `线圈电感 H`。
   - 当前代码里 `AxisParameters.Inductance` 注释为 `mH`，`PhysicsService` 又把 `inductance_mH / 1000.0` 转成 H。
   - 如果用户按 Excel 输入 `0.4`，代码会当成 `0.4mH = 0.0004H`，计算会严重偏小。
   - 建议：代码内部统一使用 `H`，字段命名改为 `InductanceH` 或至少注释改为 H，并删除 `/1000.0`。

2. **第二优先级：Excel 完整计算结果对象化**
   - 当前 `PhysicsService.MagneticFieldToSignalVoltage(...)` 只返回信号发生器 Vpp。
   - 客户 Excel 现在不只要 Vpp，还要：
     - 感抗 XL
     - 阻抗模值 |Z|
     - 相位角 Φ
     - 信号发生器电压峰峰值
     - 放大后电压峰峰值
     - Ipp / Ip / Irms
     - Brms / Bp
     - 超载状态
   - 建议新增 `MagneticCalculationResult`，不要只返回一个 double。

3. **第三优先级：最大频率算法**
   - 更新后的 Excel 新增了“确定磁场强度后，最大频率计算”。
   - 公式核心是：
     ```text
     fMax = SQRT((100 * k / Bp)^2 - R_total^2) / (2 * PI() * L_min) * 0.9
     ```
   - 其中：
     - `100` 是功放最大输出峰值电压，来自 `200Vpp / 2`
     - `k` 是线圈常数 mT/A
     - `Bp` 是磁场峰值 mTp
     - `R_total = 线圈内阻 + 功放输出阻抗`
     - `L_min` 取该轴频率-电感表中的最小电感，作为最高频率时的保守计算
     - `0.9` 是客户表格里加的安全余量
   - 当前代码的 `CalculateMaxFrequency(...)` 没有乘 `0.9`，而且还存在电感单位问题。

4. **第四优先级：相位方向**
   - 客户要求 X 轴旋转时：
     - 正向：CH2 = 0°，CH3 = 90°
     - 反向：CH2 = 90°，CH3 = 0°
   - 当前 `SetPhaseForDirection(leadChannel, lagChannel, direction)` 正向时给 `leadChannel = 90`，`lagChannel = 0`，这对 X 轴旋转来说正好反了。
   - 建议改成：正向第一个通道 0°，第二个通道 90°；反向交换。

5. **第五优先级：实时驱动输入框 Bug**
   - 当前 `NumberTextConverter.ConvertBack` 遇到空字符串直接返回 0。
   - 这会导致用户删除输入框里的 `0` 时立刻又变回 0。
   - 建议输入过程中允许空字符串，不要在 `PropertyChanged` 阶段强制写回 0。
   - 方案：运动输入框改为 `string` 属性承接，点击输出或 LostFocus 时再解析；或者 converter 在空值时返回 `Binding.DoNothing`。

6. **第六优先级：滚动/旋转动画区分**
   - 当前 `MotionIllustration.DrawMode` 中 `Rotation`、`Rolling`、`RealTime` 都调用 `DrawOrbit(...)`，所以滚动和旋转视觉上基本一样。
   - 客户明确要求滚动运动逻辑和图形显示不能与旋转完全一致。
   - 建议新增 `DrawRolling(...)`，表现为“沿轴推进 + 局部圆周滚动”的轨迹。

---

## 二、更新后 Excel 的关键数据

### 1. X / Y / Z 轴主表

| 轴 | 线圈内阻 Ω | 功放输出阻抗 Ω | 10Hz 电感 H | 频率 Hz | 线圈常数 mT/A | 磁场峰值 mTp | 信号发生器 Vpp | 功放后 Vpp | Ip A | 最大频率 Hz |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| X | 11.41 | 25 | 0.4 | 10 | 21.22 | 20 | 4.169145 | 83.382903 | 0.942507 | 64.885531 |
| Y | 11.41 | 25 | 0.4 | 10 | 21.22 | 10 | 2.084573 | 41.691452 | 0.471254 | 124.769312 |
| Z | 51.34 | 0 | 0.51 | 10 | 22.46 | 10 | 2.694170 | 53.883402 | 0.445236 | 111.856466 |

### 2. X/Y 轴频率-电感表

| 频率 Hz | 电感 H |
|---:|---:|
| 40 | 0.22 |
| 30 | 0.24 |
| 20 | 0.28 |
| 10 | 0.40 |

### 3. Z 轴频率-电感表

| 频率 Hz | 电感 H |
|---:|---:|
| 40 | 0.28 |
| 30 | 0.30 |
| 20 | 0.34 |
| 10 | 0.51 |

---

## 三、Codex 执行提示词

下面整段直接复制给 Codex 使用。

```md
# 任务：按客户更新 Excel 修正智能磁驱信号发生器系统

你现在接手仓库：

`lihe804/IntelligentMagneticDriveSignalGeneratorSystem`

这是一个 `.NET 8 + WPF + MVVM` 工业上位机项目，主程序目录是：

`MagneticDrive/MagneticDrive.App`

测试项目目录是：

`MagneticDrive/MagneticDrive.Tests`

不要重写项目，不要大改架构，不要改远端代码。请在本地分支完成修改。

---

## 0. 先确认代码结构

先扫描这些文件：

- `MagneticDrive/MagneticDrive.App/Services/PhysicsService.cs`
- `MagneticDrive/MagneticDrive.App/Models/AxisParameters.cs`
- `MagneticDrive/MagneticDrive.App/Models/PowerAxisParameters.cs`
- `MagneticDrive/MagneticDrive.App/Services/ConfigurationService.cs`
- `MagneticDrive/MagneticDrive.App/ViewModels/MotionModeViewModel.cs`
- `MagneticDrive/MagneticDrive.App/ViewModels/RealTimeViewModel.cs`
- `MagneticDrive/MagneticDrive.App/Services/ScpiProtocolService.cs`
- `MagneticDrive/MagneticDrive.App/Services/ScpiCommandBuilder.cs`
- `MagneticDrive/MagneticDrive.App/Converters/NumberTextConverter.cs`
- `MagneticDrive/MagneticDrive.App/Controls/MotionIllustration.cs`
- 所有 `Views/*.xaml`
- 所有运动模式 ViewModel

先输出你准备改哪些文件，再开始改。

---

## 1. 核心修正：电感单位统一为 H

客户更新后的 Excel 表格明确写的是：

`线圈电感` 单位：`H`

当前代码中 `AxisParameters.Inductance` 注释为 `mH`，`PhysicsService` 又把 `inductance_mH / 1000.0` 转成 H，这会导致如果输入 `0.4`，实际按 `0.0004H` 计算，严重错误。

必须修正：

1. 代码内部统一使用 `H`。
2. 建议将参数名改为：
   - `InductanceH`
   - `GetInductanceAtH(...)`
3. 如果为了兼容旧 XML 暂时不能改字段名，也必须把注释和计算语义改成 H。
4. 删除所有 `inductance_mH / 1000.0`。
5. 搜索并修正：
   - `inductance_mH`
   - `L_mH`
   - `线圈电感 (mH)`
   - `/ 1000.0`
   - `mH`
6. 配置界面如果显示单位，也改成 `H`。
7. settings.xml 中的 `L_X`、`L_Y`、`L_Z` 按 H 保存。

---

## 2. 按 Excel 新增完整计算结果对象

当前 `PhysicsService.MagneticFieldToSignalVoltage(...)` 只返回一个 `double`，不够。

新增模型：

```csharp
public sealed class MagneticCalculationInput
{
    public Axis Axis { get; init; }
    public double CoilResistanceOhm { get; init; }
    public double AmplifierOutputResistanceOhm { get; init; }
    public double InductanceH { get; init; }
    public double FrequencyHz { get; init; }
    public double CoilConstantMtPerA { get; init; }
    public double TargetMagneticFieldPeakMt { get; init; }
    public double AmplifierGain { get; init; } = 20.0;
    public double AmplifierMaxOutputVpp { get; init; } = 200.0;
    public double MaxCurrentPeakA { get; init; } = 1.0;
}

public sealed class MagneticCalculationResult
{
    public Axis Axis { get; init; }
    public double TotalResistanceOhm { get; init; }
    public double InductiveReactanceOhm { get; init; }
    public double ImpedanceMagnitudeOhm { get; init; }
    public double PhaseAngleDegree { get; init; }
    public double SignalGeneratorVoltageVpp { get; init; }
    public double AmplifierOutputVoltageVpp { get; init; }
    public double CurrentPeakToPeakA { get; init; }
    public double CurrentPeakA { get; init; }
    public double CurrentRmsA { get; init; }
    public double CoilConstantMtPerA { get; init; }
    public double MagneticFieldRmsMt { get; init; }
    public double MagneticFieldPeakMt { get; init; }
    public bool IsVoltageOverload { get; init; }
    public bool IsCurrentOverload { get; init; }
    public bool IsOverload => IsVoltageOverload || IsCurrentOverload;
    public string? WarningMessage { get; init; }
}
```

在 `PhysicsService` 中新增：

```csharp
public static MagneticCalculationResult Calculate(MagneticCalculationInput input)
```

公式必须与 Excel 一致：

```text
R_total = 线圈内阻 + 功放输出阻抗
XL = 2 * PI() * f * L_H
Z = SQRT(R_total^2 + XL^2)
Φ = DEGREES(ATAN(XL / R_total))

Brms = Bp / SQRT(2)
Irms = Brms / k
Ip = Irms * SQRT(2)
Ipp = Ip * 2

功放后输出峰峰值 VoutVpp = Ipp * Z
信号发生器输出峰峰值 SignalVpp = VoutVpp / Gain
```

注意：

```text
功放后输出峰值 VoutPeak = VoutVpp / 2
信号发生器峰值 = SignalVpp / 2
```

客户强调：内部计算要清楚区分峰值和峰峰值，不能把峰峰值当峰值。

---

## 3. 按更新 Excel 内置默认参数

若配置文件不存在，默认参数必须按下面设置。

X轴：

```text
线圈内阻 Rcoil = 11.41 Ω
功放输出阻抗 Rout = 25 Ω
线圈常数 k = 21.22 mT/A
最大电流峰值 IpMax = 1 A
功放最大输出 Vpp = 200 Vpp
Gain = 20
电感表：
10Hz -> 0.40 H
20Hz -> 0.28 H
30Hz -> 0.24 H
40Hz -> 0.22 H
```

Y轴：

```text
线圈内阻 Rcoil = 11.41 Ω
功放输出阻抗 Rout = 25 Ω
线圈常数 k = 21.22 mT/A
最大电流峰值 IpMax = 1 A
功放最大输出 Vpp = 200 Vpp
Gain = 20
电感表：
10Hz -> 0.40 H
20Hz -> 0.28 H
30Hz -> 0.24 H
40Hz -> 0.22 H
```

Z轴：

```text
线圈内阻 Rcoil = 51.34 Ω
功放输出阻抗 Rout = 0 Ω
线圈常数 k = 22.46 mT/A
最大电流峰值 IpMax = 1 A
功放最大输出 Vpp = 200 Vpp
Gain = 20
电感表：
10Hz -> 0.51 H
20Hz -> 0.34 H
30Hz -> 0.30 H
40Hz -> 0.28 H
```

---

## 4. 电感表插值逻辑

保留 `AxisParameters.InductanceTable`，但单位改为 H。

实现逻辑：

1. 10/20/30/40Hz 精确命中时直接返回表值。
2. 10~40Hz 中间值使用线性插值。
3. 小于 10Hz 返回 10Hz 电感。
4. 大于 40Hz 返回 40Hz 电感，同时给出风险提示。
5. 计算最大频率时，使用电感表中的最小电感 `L_min`，也就是最高频率对应的电感。

不要在 `GetInductanceAt` 里对 table.Sort() 原地排序，避免每次调用改变集合顺序。改成：

```csharp
var ordered = table.OrderBy(p => p.Frequency).ToList();
```

---

## 5. 最大频率计算按 Excel 修正

新增或修正：

```csharp
public static double? CalculateMaxFrequencyByExcelRule(
    double targetFieldPeakMt,
    double coilConstantMtPerA,
    double totalResistanceOhm,
    double minInductanceH,
    double amplifierMaxOutputVpp = 200.0,
    double safetyFactor = 0.9)
```

公式：

```text
VoutPeakMax = amplifierMaxOutputVpp / 2 = 100
Zmax = VoutPeakMax * k / Bp
fMax = SQRT(Zmax^2 - R_total^2) / (2 * PI() * L_min) * 0.9
```

也就是 Excel 公式：

```text
=SQRT((100*k/Bp)^2 - R_total^2) / (2*PI()*L_min) * 0.9
```

如果：

```text
Bp <= 0
k <= 0
L_min <= 0
Zmax^2 - R_total^2 <= 0
```

则返回 null，并在 UI 提示“当前目标磁场过大，无法在功放电压限制内输出”。

用更新 Excel 验收：

```text
X轴：
Bp = 20mTp
k = 21.22
R_total = 11.41 + 25 = 36.41
L_min = 0.22H
fMax ≈ 64.88553091986834Hz

Y轴：
Bp = 10mTp
k = 21.22
R_total = 36.41
L_min = 0.24H
fMax ≈ 124.76931168579418Hz

Z轴：
Bp = 10mTp
k = 22.46
R_total = 51.34
L_min = 0.28H
fMax ≈ 111.85646617170447Hz
```

---

## 6. 超载保护

Excel 标注：

```text
放大后电压峰峰值 Vpp 不可 > 200Vpp
电流峰值 Ip 不可 > 1Ap
```

在 `MagneticCalculationResult` 中判断：

```csharp
IsVoltageOverload = AmplifierOutputVoltageVpp > 200.0;
IsCurrentOverload = CurrentPeakA > 1.0;
```

所有输出命令发送前必须判断：

```text
如果任一工作通道 IsOverload = true：
1. 禁止调用 Protocol.SetRotation / SetConicalSwing / SetShakingSwing / SetDirectional
2. UI 弹窗提示“超载，禁止输出”
3. 提示具体原因：
   - 功放输出电压峰峰值 xxx.xx Vpp > 200 Vpp
   - 电流峰值 x.xx A > 1 A
```

---

## 7. 修正 MotionModeViewModel 计算链路

当前 `MotionModeViewModel.CalculateVoltage(...)` 只拿到一个 Vpp。

请改成：

```csharp
protected MagneticCalculationResult CalculateAxis(...)
protected double CalculateSignalGeneratorVpp(...)
protected bool ValidateCalculationOrWarn(...)
```

所有运动模式里：

1. 先计算所有参与通道的 `MagneticCalculationResult`。
2. 先检查超载。
3. 再取 `SignalGeneratorVoltageVpp` 发送给 FY8300。
4. UI 显示最大频率、最大磁场和超载原因。

---

## 8. 相位逻辑修正

当前 `ScpiProtocolService.SetPhaseForDirection(...)` 正向时：

```csharp
leadChannel = 90
lagChannel = 0
```

客户要求 X轴旋转时：

```text
正向：CH2 = 0°，CH3 = 90°
反向：CH2 = 90°，CH3 = 0°
```

请把方法改成更清晰的命名：

```csharp
private async Task SetQuadraturePhaseAsync(int firstChannel, int secondChannel, RotationDirection direction, CancellationToken ct)
{
    if (direction == RotationDirection.Forward)
    {
        await _serial.SendCommandAsync(ScpiCommandBuilder.SetPhase(firstChannel, 0), ct);
        await _serial.SendCommandAsync(ScpiCommandBuilder.SetPhase(secondChannel, 90), ct);
    }
    else
    {
        await _serial.SendCommandAsync(ScpiCommandBuilder.SetPhase(firstChannel, 90), ct);
        await _serial.SendCommandAsync(ScpiCommandBuilder.SetPhase(secondChannel, 0), ct);
    }
}
```

并替换所有 `SetPhaseForDirection(...)` 调用。

对 X 轴旋转必须验收：

```text
SetRotation(Axis.X, Forward)  -> CH2 0°, CH3 90°
SetRotation(Axis.X, Reverse)  -> CH2 90°, CH3 0°
```

---

## 9. 频率单位检查

`ScpiCommandBuilder.SetFrequency(...)` 当前把 Hz 转成 μHz：

```csharp
microHz = frequencyHz * 1e6
```

这与 FY8300 协议示例一致。保留这个逻辑，但补充测试：

```text
100Hz -> WMF100000000
10Hz -> WMF010000000
```

不要把 UI Hz 当 kHz。

---

## 10. 输入框禁止小数点，并修复 0 无法删除

客户要求运动控制界面禁止输入小数点。

重点修复：

- `RealTimeView.xaml`
- 其他运动模式输入框
- `NumberTextConverter.cs`

当前问题：

```csharp
if (string.IsNullOrWhiteSpace(text))
    return ZeroValue(targetType);
```

这会导致输入框清空时立刻变成 0。

必须改：

方案 A，推荐：

1. 新增 `IntegerTextBoxBehavior` 或 `NumericTextBoxBehavior`。
2. 在运动控制页面输入框加：
   - 禁止 `.`
   - 禁止 `。`
   - 禁止负号，除非该字段明确允许负值
   - 禁止粘贴非法字符
3. 输入过程中允许空字符串。
4. 点击输出时再解析为整数或 double。
5. 解析失败时提示“请输入整数”。

方案 B，最小改动：

1. `NumberTextConverter.ConvertBack` 遇到空字符串返回 `Binding.DoNothing`。
2. 输入框 LostFocus 时如果为空，再设为默认值。
3. 同时添加 PreviewTextInput 限制小数点。

不要在 `PropertyChanged` 阶段强制把空输入写回 0。

---

## 11. 偏置磁场限制

按 Excel 线圈常数和 IpMax = 1A：

```text
X轴最大偏置磁场 = 21.22mT
Y轴最大偏置磁场 = 21.22mT
Z轴最大偏置磁场 = 22.46mT
```

修正 `ConicalSwingViewModel`、`DirectionalViewModel` 等涉及直流偏置的模式。

超过限制时禁止输出。

---

## 12. 通道高亮与非工作通道关闭

客户要求例如 X轴旋转：

```text
工作通道：CH2、CH3
非工作通道：CH1
CH2/CH3 高亮
CH1 自动关闭
```

协议层已经有 `TurnOffAllCore()`，但 UI 需要显示当前工作通道。

新增 ViewModel 状态，例如：

```csharp
public sealed class ChannelWorkState
{
    public bool Ch1Active { get; init; }
    public bool Ch2Active { get; init; }
    public bool Ch3Active { get; init; }
}
```

或在基类中增加：

```csharp
[ObservableProperty] private bool _isCh1Active;
[ObservableProperty] private bool _isCh2Active;
[ObservableProperty] private bool _isCh3Active;
```

运动模式启动后设置：

```text
X轴旋转 -> CH1=false, CH2=true, CH3=true
Y轴旋转 -> CH1=true, CH2=false, CH3=true
Z轴旋转 -> CH1=true, CH2=true, CH3=false
```

XAML 中将 CH 状态按钮或状态块高亮。

---

## 13. 运动命名修正：摇动摆动 -> 正弦摆动

客户要求将错误命名改成：

```text
正弦摆动
```

搜索并替换 UI 显示：

```text
摇动摆动
百摇动摆动
```

替换为：

```text
正弦摆动
```

注意：

- 类名 `ShakingSwingViewModel` 可以暂时不改，避免牵连太大。
- UI 文案、README、docs、导航按钮、模式说明要改。
- 如果 enum DisplayName 存在，也改成正弦摆动。

---

## 14. 动画修正

文件：

```text
MagneticDrive/MagneticDrive.App/Controls/MotionIllustration.cs
```

当前 `Rotation`、`Rolling`、`RealTime` 都调用 `DrawOrbit(...)`，导致滚动运动和旋转运动看起来一样。

必须修改：

1. `Rotation`：
   - 保留圆/椭圆旋转轨迹。
   - 在轨迹两端增加箭头，方向明确。

2. `ConicalSwing`：
   - 小黄色轨迹线加粗。
   - 增加至少一个方向箭头。
   - 保留直流偏置箭头。

3. `Rolling`：
   - 新增 `DrawRolling(...)`。
   - 不能再直接调用 `DrawOrbit(...)`。
   - 表现为沿选定轴方向推进，同时带局部圆周滚动。
   - 文案可显示“滚动推进”。

4. `Helical`：
   - 螺旋线两端增加箭头，明确方向。

---

## 15. 单元测试必须补充

在 `MagneticDrive/MagneticDrive.Tests/PhysicsServiceTests.cs` 中新增测试。

### X 轴 Excel 样例

```text
Rcoil = 11.41
Rout = 25
L = 0.4H
f = 10Hz
k = 21.22
Bp = 20mTp
Gain = 20
```

期望：

```text
XL ≈ 25.12
Z ≈ 44.234630099
Phase ≈ 34.616165676
SignalGeneratorVpp ≈ 4.169145155
AmplifierOutputVpp ≈ 83.382903108
Ipp ≈ 1.885014138
Ip ≈ 0.942507069
Irms ≈ 0.666453140
Brms ≈ 14.142135624
```

### Y 轴 Excel 样例

```text
Rcoil = 11.41
Rout = 25
L = 0.4H
f = 10Hz
k = 21.22
Bp = 10mTp
Gain = 20
```

期望：

```text
SignalGeneratorVpp ≈ 2.084572578
AmplifierOutputVpp ≈ 41.691451554
Ip ≈ 0.471253534
Irms ≈ 0.333226570
Brms ≈ 7.071067812
```

### Z 轴 Excel 样例

```text
Rcoil = 51.34
Rout = 0
L = 0.51H
f = 10Hz
k = 22.46
Bp = 10mTp
Gain = 20
```

期望：

```text
XL ≈ 32.028
Z ≈ 60.511060014
Phase ≈ 31.970657044
SignalGeneratorVpp ≈ 2.694170081
AmplifierOutputVpp ≈ 53.883401615
Ip ≈ 0.445235975
Irms ≈ 0.314829377
Brms ≈ 7.071067812
```

### 最大频率测试

```text
X轴 fMax ≈ 64.885530920
Y轴 fMax ≈ 124.769311686
Z轴 fMax ≈ 111.856466172
```

误差容忍：

```csharp
Should().BeApproximately(expected, 0.0001)
```

---

## 16. 构建验证

修改完成后运行：

```bash
dotnet restore MagneticDrive/MagneticDrive.slnx
dotnet build MagneticDrive/MagneticDrive.slnx
dotnet test MagneticDrive/MagneticDrive.Tests
```

如果 `.slnx` 在你的环境不支持，使用：

```bash
dotnet build MagneticDrive/MagneticDrive.App/MagneticDrive.csproj
dotnet test MagneticDrive/MagneticDrive.Tests/MagneticDrive.Tests.csproj
```

---

## 17. 最终输出

完成后请输出：

1. 修改文件列表
2. 每个文件改了什么
3. Excel 公式如何映射到代码
4. 电感单位从 mH 修正为 H 的说明
5. 峰值 / 峰峰值的处理说明
6. 最大频率公式说明
7. 相位修正说明
8. 输入框 0 无法删除 Bug 的原因和修复方式
9. 仍需客户确认的问题

仍需客户确认的问题只保留这 3 个：

1. 频率超过 40Hz 时，是禁止输出，还是继续用 40Hz 电感作为保守估算？
2. 运动控制界面是否所有输入都必须整数，还是只有实时驱动界面禁止小数？
3. 正式版激活码算法是否已有固定规则？
```

---

## 四、建议你先让 Codex 做的最小闭环

第一轮不要让 Codex 一次改所有 UI，容易乱。建议先让它完成这个最小闭环：

1. `PhysicsService` 电感单位改 H。
2. 新增 `MagneticCalculationResult`。
3. 通过 X/Y/Z 三个 Excel 样例单元测试。
4. 修正 `CalculateMaxFrequency`，通过三个最大频率测试。
5. 修正 `SetPhaseForDirection`。
6. 修复 `NumberTextConverter` 空字符串变 0。

这一轮通过后，再让 Codex 做动画和通道高亮。
