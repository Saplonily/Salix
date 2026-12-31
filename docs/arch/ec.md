# 场景与实体组件

`Salix.EC` 仅引用 `Salix`，`Salix.EC.2D` 额外引用 `Salix.Rendering` 与 `Salix.Collision2D`，两者共用 `Salix.EC` 命名空间。用法见 [场景与实体组件](../modules/ec.md)。

## 驱动与场景切换

`ECGame` 继承 `Game`，封闭场景调度相关的回调。`LoadScene()` 返回初始场景，`UnloadContent()` 在活动场景和待切换场景清理后执行。每帧首次进入固定更新或普通更新时标记新帧开始，在普通更新结束时复位；因此即使跳过渲染或单帧执行多个固定步，场景切换仍在帧边界确定生效，不依赖 `FrameCount`。

输入清理时机：更新期间请求 `ChangeScene` 时，`ECGame` 在普通更新结束后调用 `DiscardPendingFixedInput()`（避免影响当前固定步正在读取的窗口）；在更新之外（如绘制阶段）请求时立即丢弃。新场景启动时不再次清空窗口。

## 成员管理、索引与绘制通道

- `Scene` 的非虚更新入口划定固定步与普通帧的提交边界。`Scene.Changes` 通过单个缓冲区排队变更：每批开始固定结束位置，先处理加入/移除及 `Added` / `Removed`，再对留在场景中的新成员执行 `Awake`；回调中追加的变更留待下一批处理。
- `Entity.Add` 在挂载或排队前调用组件的 `ValidateOwner`，使 `Collider2D` 能在不令核心 EC 依赖二维类型的情况下约束所有者为 `Entity2D`。
- `DispatchInput` 通过 `GetAll<IInputHandler>()` 获取注册顺序，逐事件发送至所有活动处理者（普通组件还要求所属实体活动）；`Active` 在每次回调前实时读取。
- `Tracker` 按注册顺序维护成员，首次查询某范围与类型组合时建立匹配视图，之后增删同步更新；标签位掩码视图按加入序号维持有序。视图按引用身份移除对象。
- `SceneDrawing` 通过 `ISceneIndex` 接入同一注册路径，每个 `DrawChannel` 维护独立绘制列表，仅在成员或 `Order` 变化时重排，不影响更新与普通查询顺序。
- 结束场景仅触发 `OnEnd`、`OnSceneEnd` 与 `ISceneCleanup.Cleanup`，不逐个拆卸对象图合成 `Removed`。