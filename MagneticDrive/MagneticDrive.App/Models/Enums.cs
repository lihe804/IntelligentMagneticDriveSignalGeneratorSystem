namespace MagneticDrive.Models;

/// <summary>
/// 磁驱系统支持的七种运动模式。
/// </summary>
public enum MotionMode
{
    Rotation,
    Rolling,
    ConicalSwing,
    ShakingSwing,
    Helical,
    Directional,
    RealTime
}

/// <summary>
/// 空间坐标轴枚举，映射到信号发生器三通道：X→CH1, Y→CH2, Z→CH3
/// </summary>
public enum Axis
{
    X,
    Y,
    Z
}

/// <summary>
/// 旋转方向枚举。正向：第一个工作通道 0°，第二个工作通道 90°；反向交换。
/// </summary>
public enum RotationDirection
{
    Forward,
    Reverse
}
