# 场景与实体组件

`Salix.EC` 提供可选的 `ECGame`、`Scene`、`Entity`、`Component`、`SceneComponent` 与查询视图；需要 `Entity2D` 与 `Draw2D` 时引用 `Salix.EC.2D`。两个程序集共用 `Salix.EC` 命名空间。窗口、设备和单帧执行仍由 `SalixApplication` 管理。

## 起步与场景切换

`ECGame` 继承 `Game` 并封装场景的更新、绘制、缩放和释放。重写 `LoadScene()` 加载资源并返回初始场景；需要释放共享资源时重写 `UnloadContent()`，它在活动场景与待切换场景清理之后执行。暂停和恢复可直接重写 `OnSuspend()` 与 `OnResume()`。

```csharp
using Salix;
using Salix.EC;

sealed class MyGame : ECGame
{
    protected override Scene LoadScene() => new Level();
}

sealed class Level : Scene
{
    protected override void OnBegin()
    {
        Add(new Player());
    }

    protected override void OnUpdate(in UpdateContext context)
    {
        if (context.Input.IsKeyPressed(KeyCode.R))
        {
            Game.ChangeScene(new Level());
            return;
        }

        UpdateMembers(context);
    }
}

sealed class Player : Entity
{
    public float X { get; private set; }

    public override void Update(in UpdateContext context)
    {
        if (context.Input.IsKeyDown(KeyCode.Right))
        {
            X += 120 * context.DeltaTimeF;
        }

        base.Update(context);
    }
}
```

每个游戏同时只有一个活动场景。`Game.ChangeScene(newScene)` 仅保留一个待切换请求，于下一帧首次固定更新前（未启用固定更新时为普通更新前）生效。旧场景结束时不会自动保存状态，跨场景进度应由 `ECGame` 或外部对象持有。切换场景时，未交付给固定步的瞬时输入会被丢弃，按住状态与指针位置保留。

## 调度频率

实体与组件仅实现 `Update(in UpdateContext context)`，由场景决定在何种频率下调度：

- 默认情况下，`Scene.OnUpdate` 调用 `UpdateMembers(context)`，`Scene.OnFixedUpdate` 为空实现。
- 若按固定步长（如 60 Hz）推进成员，请在宿主配置 `FixedUpdateRate = 60`，在 `OnFixedUpdate` 中调用 `UpdateMembers(context)`，并重写 `OnUpdate` 且不调用 `base.OnUpdate(context)`。
- `UpdateMembers` 按加入顺序先更新活动的 `SceneComponent`，再更新活动的 `Entity`；`Entity.Update` 默认按挂载顺序更新活动组件。
- `context.Input` 自动对应当前阶段的 `FixedInput` 或 `FrameInput`；`context.Scaled(0.5)` 缩放向下游传递的步长而不改变调用次数；`context.WithInput(InputContext.Empty)` 可屏蔽下游输入。

无需宿主时也可直接实例化 `Scene` 并手动调用 `Update` 或 `FixedUpdate`（适合纯逻辑测试），使用 `using` 释放；该模式下不可访问 `Game`，也不会触发 `OnSceneBegin` / `OnSceneEnd`。

## 广播输入事件

需要区分同一窗口内多次点击时，实体或组件可实现 `IInputHandler`，由场景在更新中显式调用 `DispatchInput(context.Input)`（`UpdateMembers` 不自动广播）：

```csharp
sealed class PracticeScene : Scene
{
    protected override void OnBegin() => Add(new PressCounter());

    protected override void OnUpdate(in UpdateContext context)
    {
        DispatchInput(context.Input);
        UpdateMembers(context);
    }
}

sealed class PressCounter : Entity, IInputHandler
{
    public int Count { get; private set; }

    public void HandleInput(in InputEvent inputEvent)
    {
        if (inputEvent.Kind == InputEventKind.Key && inputEvent.Key == KeyCode.Space &&
            inputEvent.IsDown && !inputEvent.IsRepeat)
        {
            Count++;
        }
    }
}
```

事件按场景注册顺序发送给所有活动处理者（普通组件还要求所属实体处于活动状态），广播不消费事件。

当多个实体竞争同一次按压时，可由 `SceneComponent` 持有一个 [PointerTracker](../guide/input.md#指针追踪pointertracker)，在 `Update` 中遍历 `Process(context.Input)`。例如 [Playground](../../samples/Salix.Sample.Pointers/PlaygroundPage.cs) 让卡牌实体与画布手柄共用槽位类型，按绘制顺序挑选最上层卡牌。移除或禁用目标时立即 `Release` 并停止命中它，不必等待成员变更提交；场景清理时调用 `Reset`。

## 成员变更与生命周期

建模上，具备独立身份的对象通常直接继承 `Entity`；仅在需要独立组合、启停或按类型查询某项能力时（如多个平台共享的 `SolidCollider`）提取为 `Component`。

增删生效时机：

| 阶段 | 生效时机 |
| --- | --- |
| 实体尚未加入场景 | 组件立即挂载或卸载 |
| 场景空闲时 | 立即提交 |
| `OnBegin` / `OnFixedUpdate` / `OnUpdate` 期间 | 当前批结束后统一提交 |
| `Added` / `Awake` / `Removed` 回调期间 | 排入下一批 |
| `OnRender` 或清理阶段 | 不允许修改成员、标签或绘制顺序 |

本轮请求移除的对象仍会完成当前更新；需立即停止更新可设 `Active = false`。每批先执行加入/移除及 `Added` / `Removed`，再对留在场景中的新成员触发 `Awake`。

生命周期接口：

- `ISceneBegin`：初始批次完成后触发一次 `OnSceneBegin`（后续动态加入的成员不补发）。
- `ISceneEnd`：场景结束时触发一次 `OnSceneEnd`。
- `ISceneCleanup`：主动移除或场景结束时触发一次 `Cleanup`，用于释放专属资源或取消订阅（不释放借用的共享资源）。

## 查询与标签

| 范围 | 首个匹配（缺失返回 `null`） | 全部匹配 |
| --- | --- | --- |
| 实体 | `GetEntity<T>()` | `GetEntities<T>()` |
| 实体上的组件 | `GetComponent<T>()` | `GetComponents<T>()` |
| 场景组件 | `GetSceneComponent<T>()` | `GetSceneComponents<T>()` |
| 全部 | `Get<T>()` | `GetAll<T>()` |

查询支持类、基类与接口，按注册顺序返回，不受 `Active`、`Visible`、通道和 `Order` 影响。返回的集合为持续更新的只读视图，可缓存引用，遍历期间不得修改成员资格。

`Entity.Tags` 为 32 位位掩码，`scene.GetEntities(mask)` 匹配任意命中位。配合 `UpdateOnly(context, mask)` 可实现暂停逻辑：

```csharp
sealed class PausableLevel : Scene
{
    public const uint Menu = 1u << 0;
    public const uint Overlay = 1u << 1;
    public bool Paused { get; private set; }

    protected override void OnUpdate(in UpdateContext context)
    {
        if (!Paused)
        {
            Paused = context.Input.IsKeyPressed(KeyCode.Escape);
            return;
        }

        if (context.Input.IsKeyPressed(KeyCode.Space))
        {
            Paused = false;
            Game.DiscardPendingFixedInput();
            return;
        }

        UpdateOnly(context, Menu | Overlay);
    }

    protected override void OnFixedUpdate(in UpdateContext context)
    {
        if (!Paused)
        {
            UpdateMembers(context);
        }
    }
}
```

## 二维绘制与碰撞

引用 `Salix.EC.2D` 后，实体可继承 `Entity2D`。

在 `Scene.OnRender` 中打开 `RenderFrame` / `RenderPass` 后，调用 `this.Draw2D(canvas)` 绘制默认通道，或传入 `DrawChannel` 实例绘制指定通道（如 HUD）。通道按引用身份区分；同通道内 `Order` 较小的先绘制，相等时按加入顺序。修改 `Order` 或通道不影响更新顺序。

```csharp
private static readonly DrawChannel Hud = new();

private void DrawView(Canvas2D screen, Matrix3x2 worldToScreen)
{
    this.Draw2D(screen.Transformed(worldToScreen));
    this.Draw2D(screen, Hud);
}
```

传入 `Entity2D.Draw(canvas)` 的画布不自动平移至 `entity.Position`；`base.Draw(canvas)` 按挂载顺序绘制实现 `IDraw2D` 且可见的组件。

碰撞组件与场景查询见 [二维碰撞](collision-2d.md)。