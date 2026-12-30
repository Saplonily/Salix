# 二维碰撞

`Salix.Collision2D` 仅依赖 .NET（命名空间 `Salix.Collision`）；`Salix.EC.2D` 负责从场景获取候选组件。用法见 [二维碰撞](../modules/collision-2d.md)。

## 图元与接触区域

- `Shape2` 将类型标记置于内嵌联合体外，联合体重叠存储 `Box2`、`Circle2`、`Capsule2`、`OrientedBox2` 或 `RoundedBox2`。轴对齐/圆角矩形直接平移对角点；圆、胶囊与旋转矩形先平移中心/端点再计算外包框，避免舍入遗漏候选。
- `ContactRegion` 将“A 平移至与 B 接触或重叠”表达为所有 `b - a` 的集合，各图元拆解为“中心对称凸内核 + 扩张半径”。轴对齐内核仅存对角点；一般多边形将两组半轴归至同一半平面排序并合并平行边，最多四个方向、八个顶点。
- 多边形检测中，原点位于内核内时由最短出口确定分离法线与深度（等深时优先选择趋向运动方向的出口）。无半径直接求各边开半平面交集；有半径时分别测试直边与受相邻边方向限制的圆弧。候选命中时间以 `double` 比较，公开 `Fraction` 为 `float`。

## 扫掠落点与场景接入

`Collision2D.Cast` 分离几何命中时刻与可安全赋回的 `SafePosition`：完整位移的舍入终点若引入新重叠，亦视为终点阻挡；选出最早命中后，以实际实体位置重新检查全部符合筛选条件的目标，若引入新重叠则先回退一个可表示位置，再在起点与阻挡点间二分。`ICastTargets` 通过受约束泛型分别接入纯几何集合与场景候选，避免几何库反向依赖 EC。

在 `Salix.EC.2D` 中，`Collider2D` 通过 `OneOrMany<Shape2>` 内联单图元、复制多图元；`SceneCollision` 复用 `GetComponents<T>()` 视图，`OverlapQuery` 每个枚举器持独立游标，Cast 与 Raycast 直接跟踪最近命中，不分配临时结果列表。