# Android 宿主

`Salix.Android` 用原生 `Activity` 和 `SurfaceView` 驱动 `Game`，不需要 MAUI。Android 项目单独构建，桌面解决方案不需要安装 Android 工作负载。

## 运行 HelloQuad

准备 .NET 11 SDK、`android` 工作负载、Android SDK、JDK 21 和[着色器构建工具](../build-and-run.md#环境要求)。设备须运行 Android 7.0（API 24）或更高版本，支持 OpenGL ES 3.0。启用 USB 调试并授权后，在仓库根目录执行（将 `<serial>` 替换为设备序列号）：

```powershell
adb devices -l
dotnet run --project samples\Salix.Sample.HelloQuad.Android -c Debug -f net11.0-android --device <serial>
```

[Android 入口](../../samples/Salix.Sample.HelloQuad.Android/MainActivity.cs) 和桌面版使用同一个 [RotatingQuadApplication](../../samples/Salix.Sample.HelloQuad/RotatingQuadApplication.cs)。屏幕旋转或视图尺寸变化时按实际像素重新计算布局。

## 运行 Pointers

```powershell
dotnet run --project samples\Salix.Sample.Pointers.Android -c Debug -f net11.0-android --device <serial>
```

[Pointer Lab](../samples.md#pointers--pointer-lab) 可从顶部标签切换七页实验。在 `Transform` 页用两指缩放和旋转，抬起一指后继续拖动；在 `Controller` 页同时操作摇杆和按钮；在 `Ink` 页用 `Both` 对照触摸历史采样与逐帧连线。设备不提供压力时显示 `--`。在 `Playground` 页用一指拖动卡牌，另两指在空白处缩放和旋转画布，或用另一指锁定、删除正在拖动的卡牌。

## 运行 2048

```powershell
dotnet run --project samples\Salix.Sample.2048.Android -c Debug -f net11.0-android --device <serial>
```

[Android 宿主](../../samples/Salix.Sample.2048.Android/Salix.Sample.2048.Android.csproj) 通过 `SalixAssets="true"` 引用[共享游戏](../../samples/Salix.Sample.2048/PuzzleGame.cs)，将精灵集合、字体和许可证打包到 APK。长屏下计分区、棋盘与操作区纵向排列，宽屏下棋盘移至右侧。点按 `Play` 开始，在棋盘上滑动合并方块，点按 `New game` 重开。按住按钮后移到按钮外松开可取消操作。也可用物理键盘的 `Enter`、方向键或 `WASD` 和 `R`。

[入口](../../samples/Salix.Sample.2048.Android/MainActivity.cs) 在 `CreateGame` 中调用 `new PuzzleGame(CreateAssetSource())`。`CreateAssetSource()` 默认读取 APK 的 `assets/Content/`；自定义 `SalixContentRoot` 时传入相同的目录名。使用普通 Activity 时可直接创建 `new AndroidAssetBlobSource(Assets!)`，它借用系统的 `AssetManager`。资源键以 `/` 分隔，不包含 `assets/` 或内容根目录前缀。详见[跨项目资源](../modules/resources.md#跨项目资源)。

## 运行 Gameplay 和 Skytrail

```powershell
dotnet run --project samples\Salix.Sample.Gameplay.Android -c Debug -f net11.0-android --device <serial>
dotnet run --project samples\Salix.Sample.Skytrail.Android -c Debug -f net11.0-android --device <serial>
```

Gameplay 请求竖屏，在安全区域内纵向排列三条曲线、节拍和滑动托盘。点按顶部按钮暂停或恢复曲线，点按底部托盘区域开关托盘。Skytrail 请求横屏，支持两个横向方向；16:9 画面及 HUD 在安全区域内等比居中，较宽的两侧留边以山影和星点装饰。拖动左下摇杆左右移动，松手后摇杆回中；可用另一根手指点按右下 `JUMP` 键同时跳跃。游戏仅在触摸从控件内开始时接管该触摸。两款示例均保留桌面键盘操作，并从 APK Assets 读取资源；Gameplay 使用位图字体，Skytrail 还使用精灵图集和 GLES Canvas 着色器。

## 独占 Activity

应用项目使用 `net11.0-android`，`SupportedOSPlatformVersion` 至少为 `24`。引用 `Salix.Android` 和游戏使用的可选模块；不引用 `Salix.Desktop`。在 [AndroidManifest.xml](../../samples/Salix.Sample.HelloQuad.Android/AndroidManifest.xml) 中声明 GLES 3.0 要求。以 `SalixActivity` 为入口，提供每次都能创建新实例的游戏工厂：

```csharp
using Android.App;
using Salix;
using Salix.Android;

[Activity(MainLauncher = true, Exported = true)]
public sealed class MainActivity : SalixActivity
{
    protected override Game CreateGame() => new MyGame();

    protected override void Configure(SalixApplicationBuilder builder)
        => builder.ConfigureLoop(loop => loop.FixedUpdateRate = 60);
}
```

`Configure` 可设置窗口、图形与循环选项，宿主负责装配 Android 平台和 GLES 后端。`Configure` 和 `CreateGame` 均在游戏线程执行，不要在其中直接操作 Android 视图。游戏请求退出后，`SalixActivity` 关闭当前 Activity。

## 嵌入现有布局

已有 Activity 时，在 UI 线程创建 `AndroidGameHost`，把 `View` 加入布局并转发生命周期。以下示例中的 `container` 是 Activity 的 `ViewGroup`：

```csharp
_host = new AndroidGameHost(this, () => new MyGame());
_host.Exited += (_, _) => Finish();
container.AddView(_host.View);
_host.View.RequestFocus();
```

- 在 `base.OnResume()` 后调用 `_host.Resume()`，在 `base.OnPause()` 前调用 `_host.Pause()`，在 `OnDestroy()` 中释放 `_host`。移除整个游戏区域时也要释放宿主。
- 在 UI 线程调用 `_host.RequestExit()` 可主动结束游戏，包括暂停期间。`Exited` 在游戏资源释放后回到 UI 线程触发；直接释放宿主不触发该事件。
- 游戏回调和系统返回处理程序使用[游戏线程的同步上下文](lifecycle-and-loop.md#异步操作与游戏线程)。默认捕获该上下文的 `await` 回到游戏线程，而不是 Android UI 线程。更新 UI 请异步投递，不要同步等待 UI 线程；销毁 Surface 时 UI 线程必须等游戏线程停止使用它。

## 安全区域

`Window.SafeArea` 是相对于 Surface 左上角的物理像素矩形，避开可见的系统栏和屏幕缺口。父布局已留出的空间不重复扣除。它不包含软键盘或系统边缘手势的避让策略。游戏仍使用完整的 `ClientWidth` 和 `ClientHeight` 开始渲染帧，背景可以铺满画面，交互控件则按安全区域布局。

系统栏显隐或视图移动可能只改变安全区域，不触发 `OnResize`。在更新时读取它，为绘制与命中测试保存同一份布局。安全区域为空时跳过相关 UI 的布局、输入和绘制。

```csharp
var area = Window.SafeArea;
if (area.Width > 0 && area.Height > 0)
{
    var layout = ViewportLayout.Fit(480, 720, area);
    var input = FrameInput.Transformed(layout.InverseTransform);
    // Use the same layout with pass.CreateCanvas(layout).
}
```

[2048](../../samples/Salix.Sample.2048/PuzzleLayout.cs) 将整个窗口的两个对角映射回设计坐标来铺满背景，棋盘、按钮和弹窗使用安全区域。是否在系统栏下绘制由 Activity 决定，宿主不会给嵌入的视图添加内边距。

## 系统返回

通过 `Window.GetFeature<IBackNavigation>()` 查询返回能力。进入可返回的页面时设置 `Handler`，回到根页面时设为 `null`，让系统处理返回和相应的预测性动画。不要等到手势提交后再判断是否接管。处理程序在游戏线程的帧间执行，取消手势不会触发它，系统返回也不会生成键盘事件。

```csharp
private void ShowMenu(bool visible)
{
    _menuVisible = visible;
    var back = Window.GetFeature<IBackNavigation>();
    if (back is not null) back.Handler = visible ? () => ShowMenu(false) : null;
}
```

`SalixActivity` 自动衔接系统返回。使用 [2048 的清单](../../samples/Salix.Sample.2048.Android/AndroidManifest.xml) 中的 `android:enableOnBackInvokedCallback="true"` 启用 Android 13 及以上的原生返回回调。游戏失焦、暂停、失去 Surface 或结束时不接管返回。2048 对局中返回会询问是否离开，再次返回取消，点按 `Return to title` 回到标题页。标题页的返回由系统处理。

嵌入现有 Activity 时，外层应用负责返回优先级。在 UI 线程读取 `AndroidGameHost.CanHandleBack`，订阅 `CanHandleBackChanged` 以按需注册或注销系统回调。仅在返回提交时调用 `TryHandleBack()`；返回值表示是否已投递给游戏，不等待游戏处理。不要在 `CanHandleBack` 为假时保留拦截回调。

## 应用私有存储

在 `SalixActivity` 中调用 `CreateUserStorage()` 和 `CreateCacheStorage()`，将返回的 `IStorage` 传给共享游戏。两者分别使用应用的 `FilesDir` 和 `CacheDir`，不需要外部存储权限。存档和设置放在用户存储中；系统可清除缓存，缓存中只应放可重建的数据。

```csharp
protected override Game CreateGame()
    => new MyGame(CreateAssetSource(), CreateUserStorage(), CreateCacheStorage());
```

应在进度变化时及时保存，不要等到 Activity 销毁。写入和枚举示例见[可写存储](../modules/resources.md#可写存储)。

## 帧、资源与输入

- Activity 已恢复且 Surface 尺寸为正时才调度帧。首帧和恢复首帧的 `DeltaSeconds` 为 `0`，不补算后台时间。调度跟随系统显示节拍；即使关闭垂直同步，软件限帧也只能跳过部分显示节拍。
- 暂停或失去 Surface 会触发 `OnSuspend` 并清空输入。Surface 替换保留 EGL 上下文和游戏资源；恢复时调用 `OnResume`，即使同尺寸替换也会在下一帧更新前收到 `OnResize`。Activity 重建或运行中的 EGL 上下文丢失会创建新的游戏实例。进度应及时持久化，不能依赖进程被回收前必有 `OnUnload`。
- 默认需要原生 sRGB 表面，不满足时明确报错；允许线性输出的应用可在 `ConfigureGraphics` 中设置 `UseSrgbBackbuffer = false`。自定义着色器须包含 [`GlslEs300` 变体](../modules/resources.md#着色器输出目标)。
- 窗口由 Android 布局管理，`ClientWidth`、`ClientHeight` 为 Surface 物理像素；`DpiScale` 为显示密度。标题仅保存在窗口对象中，窗口大小、显示、模式切换与鼠标捕获不由游戏控制。
- 通过[多点触摸](input.md#多点触摸)读取手指、笔尖和橡皮擦接触。移动事件包含系统提供的历史采样，压力取决于设备支持。系统接管手势时应放弃被取消的交互。触摸不模拟鼠标，笔悬停与侧键不在接触事件中。
- 视图获得焦点后接收物理键盘按键、重复和可打印字符，暂不提供软键盘或 IME。
