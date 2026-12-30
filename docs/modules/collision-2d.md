# 二维碰撞

`Salix.Collision2D` 为纯 .NET 二维几何库（命名空间 `Salix.Collision`），不依赖场景、窗口或图形后端；`Salix.EC.2D` 在此基础上提供 `Collider2D` 与按组件类型筛选的场景查询。本模块仅执行几何检测，不修改位置、速度或实现刚体响应。

## 面积图元

```csharp
using System.Numerics;
using Salix.Collision;

Box2 body = new(new Vector2(-8, -20), new Vector2(16, 20));
Circle2 sensor = new(Vector2.Zero, 6);
Shape2 shape = body;

bool inside = body.Contains(new Vector2(0, -1));
bool overlap = Collision2D.Overlaps(body, sensor);
Box2 bounds = shape.Bounds;
```

| 图元 | 构造参数 | `Contains` 边界约定 |
| --- | --- | --- |
| `Box2` | 左上角与尺寸（或 `FromMinMax` / `FromCenter`） | 含左、上边，不含右、下边 |
| `Circle2` | 圆心与半径 | 仅严格内部 |
| `Capsule2` | 两端点与半径（或 `Segment2` 与半径） | 仅严格内部 |
| `OrientedBox2` | 中心、尺寸与旋转弧度（Y 向下时正值为顺时针） | 自身局部坐标系内同 `Box2` |
| `RoundedBox2` | 外框 `Box2`（或左上角与尺寸）及圆角半径 | 有圆角时仅严格内部，半径为 `0` 时同 `Box2` |

边长或半径为 `0` 时图元为空且不参与命中；负值或非有限值抛出 `ArgumentOutOfRangeException`。`RoundedBox2` 的圆角半径自动限制在短边的一半以内。

`Overlaps` 要求正面积交集，贴边、相切和角点接触均不算重叠。检测站立地面通常向下执行一小段 `Cast` 并检查命中法线方向。

## 线段与复合形状

`Segment2` 表示闭线段（含两端点），不能隐式转换为 `Shape2`。判断线段与其他线段或面积图元是否有公共点使用 `Collision2D.Intersects`（相切、端点重合和沿边均返回 `true`）。

多个形状通过 `ReadOnlySpan<Shape2>` 表示几何并集：

```csharp
ReadOnlySpan<Shape2> actor = [body, new Circle2(new Vector2(0, -24), 5)];
ReadOnlySpan<Shape2> obstacles = [new Box2(32, -16, 4, 16), new Box2(48, -16, 4, 16)];
bool blocked = Collision2D.Overlaps(actor, new Vector2(30, 0), obstacles, Vector2.Zero);
```

`Shape2.GetBounds(actor, position)` 返回整体轴对齐外包框。

## 穿透、扫掠与射线

- `ComputePenetration`：返回将第一个图元移出第二个图元的最短平移（`Normal`、`Depth`、`Translation`），不修改输入坐标。
- `Cast`：沿直线平移扫掠，返回最早阻挡时刻的 `Fraction`（`[0, 1]`）、`Normal`（由目标指向移动方）和 `SafePosition`。
- `Raycast`：沿有限线段查找最近进入点。默认忽略起点位于图元内部的情况；传入 `hitFromInside: true` 时立即以 `Fraction = 0` 命中。

```csharp
if (Collision2D.Cast(body, position, movement, wall, out CastResult2D hit))
{
    position = hit.SafePosition;
    if (hit.Normal.Y < 0)
    {
        velocity.Y = 0;
    }
}
else
{
    position += movement;
}
```

应直接将 `hit.SafePosition` 赋回 `position`，避免通过 `position + movement * hit.Fraction` 重算引入浮点穿透。`Cast` 不解除起点已有的穿透，已有重叠需使用 `ComputePenetration` 分离。

## 场景接入：`Collider2D`

引用 `Salix.EC.2D` 后，可为 `Entity2D` 挂载一个或多个 `Collider2D`；通常按语义派生自定义类型：

```csharp
sealed class SolidCollider : Collider2D
{
    public SolidCollider(params ReadOnlySpan<Shape2> shapes) : base(shapes) { }
}

sealed class Door : Entity2D
{
    public Door()
    {
        Add(new SolidCollider(new Box2(0, 0, 16, 48)));
        Add(new Collider2D(new Box2(-12, 0, 40, 48)));
    }
}
```

`Collider2D` 持有局部形状副本，通过 `SetShape` / `SetShapes` 整体替换，通过 `Collidable` 控制是否参与查询（不受 `Active` 和 `Visible` 影响）。

场景提供三种泛型查询：

```csharp
var hits = scene.Overlap<SolidCollider>(playerBody.Shapes, nextPosition);
SolidCollider? first = hits.FirstOrDefault();

hits.Collect(reusableList);
foreach (SolidCollider solid in reusableList)
{
    solid.Collidable = false;
}
```

- `scene.Overlap<T>` 返回惰性查询，`Any()` / `FirstOrDefault()` 命中首个后即停止；遍历期间需要修改成员或开关时先调用 `Collect`。
- `scene.Cast<T>` 与 `scene.Raycast<T>` 返回最近命中，`hit.Collider` 为对应组件。
- 三种查询均支持 `filter:` 谓词及带 `TState` 的无闭包重载：

```csharp
if (scene.Cast<SolidCollider, Entity2D>(
    playerBody.Shapes, position, movement, out var hit, this,
    static (solid, self) => solid.Entity != self))
{
    position = hit.SafePosition;
}
```

查询不会自动排除发起者自身。完整示例（单向平台、移动平台携带、脚底阴影射线）见 `samples/Salix.Sample.Skytrail`。