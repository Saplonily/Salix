using Salix.EC;
using Salix.Rendering;

namespace Salix.Tests;

[TestClass]
public sealed partial class ECTests
{
    [TestMethod]
    public void LiveQueries_MatchInterfacesAndSubclassesAcrossMembershipChanges()
    {
        using Scene scene = new();
        using Scene other = new();
        var all = scene.GetAll<IMarker>();
        var parts = scene.GetComponents<IMarker>();
        var first = scene.Add(new SystemMarker());
        var owner = new Actor();
        var part = owner.Add(new Part());
        scene.Add(owner);
        var second = scene.Add(new SystemMarker());

        CollectionAssert.AreEqual(new object[] { first, owner, part, second }, all.ToArray());
        Assert.AreSame(first, scene.Get<IMarker>());
        Assert.AreSame(owner, scene.GetEntity<Entity>());
        Assert.AreSame(owner, scene.GetEntity<IMarker>());
        Assert.AreSame(part, scene.GetComponent<IMarker>());
        Assert.AreEqual(2, scene.GetSceneComponents<IMarker>().Count);
        Assert.AreEqual(0, other.GetAll<IMarker>().Count);
        Assert.ThrowsExactly<InvalidOperationException>(() => other.Add(owner));

        scene.Remove(first);
        owner.Remove(part);
        Assert.AreEqual(0, parts.Count);
        Assert.AreSame(second, scene.GetSceneComponent<IMarker>());
        owner.Add(part);
        scene.Remove(owner);
        Assert.AreEqual(0, parts.Count);
        Assert.AreSame(part, owner.GetComponent<IMarker>());
        Assert.AreEqual(2, part.Cleanups);
        other.Add(owner);
        Assert.AreSame(part, other.GetComponent<Part>());
        Assert.AreSame(second, all.Single());
    }

    [TestMethod]
    public void TagUnion_PreservesLogicalOrderAndDispatchesEachActiveMatchOnce()
    {
        using MaskedScene scene = new();
        var matches = scene.GetEntities(3);
        var a = scene.Add(new Actor());
        var b = scene.Add(new Actor { Tags = 3 });
        var c = scene.Add(new Actor { Tags = 1, Active = false });
        a.Tags = 2;
        CollectionAssert.AreEqual(new[] { a, b, c }, matches.ToArray());
        scene.Update(new UpdateContext(0.1));
        Assert.AreEqual(1, a.Updates);
        Assert.AreEqual(1, b.Updates);
        Assert.AreEqual(0, c.Updates);
        b.Tags = 2;
        a.Tags = 4;
        CollectionAssert.AreEqual(new[] { b, c }, matches.ToArray());
    }

    [TestMethod]
    public void FixedStep_CommitsAfterWholeBatchIncludingCrossEntityChanges()
    {
        using FixedScene scene = new();
        var a = scene.Add(new Actor());
        var b = scene.Add(new Actor());
        var part = b.Add(new Part());
        var added = new Actor();
        var canceled = new Actor();
        var all = scene.GetEntities<Actor>();
        a.UpdateAction = _ =>
        {
            a.UpdateAction = null;
            b.Remove(part);
            scene.Remove(b);
            scene.Add(added);
            scene.Remove(scene.Add(canceled));
            Assert.AreSame(part, scene.GetComponent<Part>());
            CollectionAssert.AreEqual(new[] { a, b }, all.ToArray());
        };
        scene.FixedUpdate(new UpdateContext(0.1));
        Assert.AreEqual(1, part.Updates);
        Assert.AreEqual(1, part.Cleanups);
        Assert.IsNull(part.Entity);
        Assert.AreEqual(0, canceled.Joins);
        Assert.AreEqual(0, added.Updates);
        CollectionAssert.AreEqual(new[] { a, added }, all.ToArray());
        scene.FixedUpdate(new UpdateContext(0.1));
        scene.Update(new UpdateContext(0.2));
        Assert.AreEqual(1, added.Updates);
        Assert.AreEqual(1, b.Updates);
    }

    [TestMethod]
    public void Awake_SeesInitialBatchAndCallbacksCanEnqueueAnotherBatch()
    {
        List<string> trace = [];
        using Scene scene = new();
        var spawner = scene.Add(new Actor());
        spawner.UpdateAction = _ =>
        {
            scene.Add(new Spawn("A", trace));
            scene.Add(new Spawn("B", trace));
        };
        scene.Update(default);
        CollectionAssert.AreEqual(new[] { "+A", "+B", "A:2", "B:2", "+C", "+D", "C:4", "D:4" }, trace);
    }

    [TestMethod]
    public void SceneComponentsRunFirst_EntityControlsLocalTimeAndComponentDispatch()
    {
        using Scene scene = new();
        var actor = scene.Add(new Actor());
        var part = actor.Add(new Part());
        var system = scene.Add(new SystemMarker());
        scene.FixedUpdate(new UpdateContext(1));
        Assert.AreEqual(0, actor.Updates);
        Assert.AreEqual(0.0, system.Time);
        actor.UpdateAction = _ => Assert.AreEqual(1.0, system.Time);
        scene.Update(new UpdateContext(2).Scaled(0.5));
        Assert.AreEqual(0.25, part.Elapsed);
        part.Active = false;
        actor.UpdateAction = null;
        scene.Update(new UpdateContext(2));
        Assert.AreEqual(0.25, part.Elapsed);
        Assert.AreEqual(3.0, system.Time);
    }

    [TestMethod]
    public void DispatchInput_BroadcastsEachEventInRegistrationOrderWithoutConsumingIt()
    {
        HostHarness host = new();
        InputScene scene = new();
        List<string> trace = [];
        var actor = scene.Add(new Actor { InputAction = e => trace.Add($"actor:{e.IsDown}") });
        actor.Add(new Part { InputAction = e => trace.Add($"part:{e.IsDown}") });
        scene.Add(new SystemMarker { InputAction = e => trace.Add($"system:{e.IsDown}") });
        actor.UpdateAction = context =>
        {
            Assert.IsTrue(context.Input.IsKeyPressed(KeyCode.Space));
            Assert.IsTrue(context.Input.IsKeyReleased(KeyCode.Space));
            Assert.AreEqual(3, context.Input.Events.Count);
            trace.Add("update");
        };

        host.Run(1, (sink, _) =>
        {
            sink.OnKeyEvent(KeyCode.Space, true, false);
            sink.OnKeyEvent(KeyCode.Space, false, false);
            sink.OnKeyEvent(KeyCode.Space, true, false);
        }, new Game(scene));

        CollectionAssert.AreEqual(new[]
        {
            "actor:True", "part:True", "system:True",
            "actor:False", "part:False", "system:False",
            "actor:True", "part:True", "system:True", "update"
        }, trace);
    }

    [TestMethod]
    public void DispatchInput_ChecksActivityImmediatelyButDefersMembershipChanges()
    {
        HostHarness host = new();
        InputScene scene = new();
        List<string> trace = [];
        var owner = scene.Add(new Actor());
        owner.InputAction = _ => owner.Active = false;
        owner.Add(new Part { InputAction = _ => trace.Add("inactive owner") });
        scene.Add(new SystemMarker { Active = false, InputAction = _ => trace.Add("inactive system") });
        var actor = scene.Add(new Actor());
        actor.Add(new Part { Active = false, InputAction = _ => trace.Add("inactive part") });
        var original = actor.Add(new Part { InputAction = _ => trace.Add("original") });
        actor.InputAction = _ =>
        {
            actor.InputAction = null;
            actor.Remove(original);
            actor.Add(new Part { InputAction = _ => trace.Add("replacement") });
        };

        host.Run(2, (sink, frame) =>
        {
            sink.OnKeyEvent(KeyCode.Space, true, false);
            if (frame == 0) sink.OnKeyEvent(KeyCode.Space, false, false);
        }, new Game(scene));

        CollectionAssert.AreEqual(new[] { "original", "original", "replacement" }, trace);
    }

    [TestMethod]
    public void DispatchInput_CanSelectSingleTransformedEventsInTheFixedStep()
    {
        HostHarness host = new() { FixedUpdateRate = 1000, MaximumDeltaTime = 0.001 };
        ClickScene scene = new();
        List<float> positions = [];
        scene.Add(new Actor { InputAction = e => positions.Add(e.Position.X) });

        host.Run(1, (sink, _) =>
        {
            sink.OnMouseMove(4, 5);
            sink.OnMouseButton(MouseButton.Left, true);
            sink.OnMouseButton(MouseButton.Left, false);
            sink.OnMouseMove(7, 8);
            sink.OnMouseButton(MouseButton.Left, true);
            host.ReachFrameTimeClamp();
        }, new Game(scene));

        CollectionAssert.AreEqual(new[] { 8f, 14f }, positions);
    }

    [TestMethod]
    public void Drawing_UsesIndependentStableChannelsAndRejectsStructuralChanges()
    {
        FakeRenderingDeviceBackend backend = new();
        using Renderer2D renderer = new(new RenderingDevice(backend));
        using RenderFrame frame = renderer.BeginFrame(20, 20);
        using RenderPass pass = frame.BeginPass(frame.Output, ClearColor.Transparent);
        Canvas2D canvas = pass.CreateCanvas();
        using Scene scene = new();
        List<string> trace = [];
        DrawChannel hud = new();
        var a = scene.Add(new Visual("A", trace) { Order = 2 });
        var b = scene.Add(new Visual("B", trace) { Order = 1, Active = false });
        var c = scene.Add(new Visual("C", trace) { DrawChannel = hud });
        scene.Add(new Visual("D", trace) { Visible = false });
        scene.Draw2D(canvas);
        scene.Draw2D(canvas, hud);
        CollectionAssert.AreEqual(new[] { "B", "A", "C" }, trace);
        trace.Clear();
        c.DrawChannel = DrawChannel.Default;
        a.Order = b.Order = c.Order = 0;
        scene.Draw2D(canvas, hud);
        scene.Draw2D(canvas);
        scene.Update(default);
        CollectionAssert.AreEqual(new[] { "A", "B", "C", "update A", "update C", "update D" }, trace);
        a.OnDraw = () => scene.Remove(a);
        Assert.ThrowsExactly<InvalidOperationException>(() => scene.Draw2D(canvas));
        scene.Remove(a);
    }

    [TestMethod]
    public void SceneChange_WaitsForNextFrameEvenWithMultipleStepsOrNoRender()
    {
        HostHarness host = new();
        var initial = new Level();
        var next = new Level();
        var game = new Game(initial);
        host.Game.LoadAction = context =>
        {
            game.OnLoad(context);
            initial.Actor.UpdateAction = _ =>
            {
                initial.Actor.UpdateAction = null;
                game.ChangeScene(next);
            };
            game.OnFixedUpdate(context, default);
            game.OnFixedUpdate(context, default);
            game.OnUpdate(context, default);
            Assert.AreSame(initial, game.Scene);
            game.OnUpdate(context, default);
            Assert.AreSame(next, game.Scene);
            Assert.AreEqual(2, initial.Actor.Updates);
            Assert.AreEqual(1, initial.Frames);
            Assert.AreEqual(1, next.Frames);
            Assert.AreEqual(0, next.Actor.Updates);
            Assert.ThrowsExactly<InvalidOperationException>(() => game.ChangeScene(initial));
            game.OnUnload(context);
        };
        host.Run(0);
        foreach (Level level in new[] { initial, next })
        {
            Assert.AreEqual(1, level.Part.Cleanups);
            Assert.AreSame(level.Actor, level.Part.Entity);
            Assert.AreSame(level, level.Actor.Scene);
            Assert.AreEqual(1, level.Part.Begins);
            Assert.AreEqual(1, level.Part.Ends);
            Assert.AreEqual(0, level.Part.Removals);
        }
    }

    [TestMethod]
    [DataRow(false, 2)]
    [DataRow(false, 4)]
    [DataRow(true, 2)]
    public void SceneChange_DropsOldEdgesButKeepsHeldKeysAndNewFrameEvents(bool fromRender, int framesPerStep)
    {
        HostHarness host = new() { FixedUpdateRate = 1000, MaximumDeltaTime = 0.001 / framesPerStep };
        var menu = new Menu();
        var level = new Level();
        var game = new Game(menu);
        if (fromRender)
        {
            menu.RenderAction = () => game.ChangeScene(level);
        }
        else
        {
            host.Platform.Window.ClientWidth = 0;
            var confirm = menu.Add(new Actor());
            confirm.UpdateAction = context =>
            {
                Assert.IsTrue(context.Input.IsKeyPressed(KeyCode.Space));
                game.ChangeScene(level);
            };
        }

        level.Actor.UpdateAction = context =>
        {
            Assert.IsTrue(context.Input.IsKeyDown(KeyCode.Space));
            Assert.IsFalse(context.Input.IsKeyPressed(KeyCode.Space));
            Assert.IsTrue(context.Input.IsKeyPressed(KeyCode.W));
            Assert.AreEqual(1, context.Input.Events.Count);
        };
        host.Run(framesPerStep, (sink, frame) =>
        {
            if (frame == 0) sink.OnKeyEvent(KeyCode.Space, true, false);
            if (frame == 1) sink.OnKeyEvent(KeyCode.W, true, false);
            host.ReachFrameTimeClamp();
        }, game);
        Assert.AreEqual(1, level.Actor.Updates);
    }

    [TestMethod]
    public void SceneChange_DoesNotInvalidateInputForTheRestOfTheCurrentFixedStep()
    {
        HostHarness host = new() { FixedUpdateRate = 1000, MaximumDeltaTime = 0.001 };
        var current = new FixedScene();
        var next = new Level();
        var game = new Game(current);
        current.Add(new Actor()).UpdateAction = _ => game.ChangeScene(next);
        var observer = current.Add(new Actor());
        observer.UpdateAction = context => Assert.IsTrue(context.Input.IsKeyPressed(KeyCode.Space));
        host.Run(2, (sink, frame) =>
        {
            if (frame == 0) sink.OnKeyEvent(KeyCode.Space, true, false);
            host.ReachFrameTimeClamp();
        }, game);
        Assert.AreEqual(1, observer.Updates);
        Assert.AreEqual(1, next.Actor.Updates);
    }

    [TestMethod]
    public void ExitWithPendingChange_CleansOwnedMembersWithoutStartingTheNextScene()
    {
        HostHarness host = new();
        Level initial = new();
        Game game = new(initial);
        Scene pending = new();
        var part = pending.Add(new Actor()).Add(new Part());
        initial.Actor.UpdateAction = _ => game.ChangeScene(pending);
        host.Game.LoadAction = context =>
        {
            game.OnLoad(context);
            game.OnFixedUpdate(context, default);
            game.OnUnload(context);
        };
        host.Run(0);
        Assert.AreEqual(1, initial.Part.Cleanups);
        Assert.AreEqual(0, part.Begins);
        Assert.AreEqual(0, part.Ends);
        Assert.AreEqual(1, part.Cleanups);
    }

    private interface IMarker { }

    private sealed class SystemMarker : SceneComponent, IMarker, IUpdate, IInputHandler
    {
        internal double Time;
        internal Action<InputEvent>? InputAction;
        public void HandleInput(in InputEvent inputEvent) => InputAction?.Invoke(inputEvent);
        public void Update(in UpdateContext context) => Time += context.DeltaTime;
    }

    private sealed class Actor : Entity, IMarker, IInputHandler
    {
        internal int Joins, Updates;
        internal Action<UpdateContext>? UpdateAction;
        internal Action<InputEvent>? InputAction;
        public void HandleInput(in InputEvent inputEvent) => InputAction?.Invoke(inputEvent);
        protected override void Added(Scene scene) => Joins++;
        public override void Update(in UpdateContext context)
        {
            Updates++;
            UpdateAction?.Invoke(context);
            base.Update(context.Scaled(0.25));
        }
    }

    private sealed class Part : Component, IMarker, IUpdate, IInputHandler, ISceneBegin, ISceneEnd, ISceneCleanup
    {
        internal int Updates, Cleanups, Begins, Ends, Removals;
        internal double Elapsed;
        internal Action<InputEvent>? InputAction;
        public void HandleInput(in InputEvent inputEvent) => InputAction?.Invoke(inputEvent);
        protected override void Removed(Scene scene) => Removals++;
        public void OnSceneBegin() => Begins++;
        public void OnSceneEnd() => Ends++;
        public void Cleanup() => Cleanups++;
        public void Update(in UpdateContext context)
        {
            Updates++;
            Elapsed += context.DeltaTime;
        }
    }

    private sealed class InputScene : Scene
    {
        protected override void OnUpdate(in UpdateContext context)
        {
            DispatchInput(context.Input);
            UpdateMembers(context);
        }
    }

    private sealed class ClickScene : Scene
    {
        protected override void OnFixedUpdate(in UpdateContext context)
        {
            foreach (InputEvent inputEvent in context.Input.Transformed(System.Numerics.Matrix3x2.CreateScale(2)).Events)
            {
                if (inputEvent.Kind == InputEventKind.MouseButton && inputEvent.IsDown)
                    DispatchInput(inputEvent);
            }
        }
    }

    private class FixedScene : Scene
    {
        protected override void OnFixedUpdate(in UpdateContext context) => UpdateMembers(context);
        protected override void OnUpdate(in UpdateContext context) { }
    }

    private sealed class MaskedScene : Scene
    {
        protected override void OnUpdate(in UpdateContext context) => UpdateOnly(context, 3);
    }

    private sealed class Game : ECGame
    {
        private readonly Scene _initial;
        internal Game(Scene initial) => _initial = initial;
        protected override Scene Load(SalixContext context) => _initial;
    }

    private sealed class Menu : Scene
    {
        internal Action? RenderAction;
        protected override void OnRender(in FrameTime time) => RenderAction?.Invoke();
    }

    private sealed class Level : FixedScene
    {
        internal readonly Actor Actor = new();
        internal readonly Part Part = new();
        internal int Frames;
        protected override void OnUpdate(in UpdateContext context) => Frames++;
        protected override void OnBegin()
        {
            Actor.Add(Part);
            Add(Actor);
        }
    }

    private sealed class Visual : Entity2D
    {
        private readonly string _name;
        private readonly List<string> _trace;
        internal Action? OnDraw;
        internal Visual(string name, List<string> trace)
        {
            _name = name;
            _trace = trace;
        }

        public override void Draw(Canvas2D canvas)
        {
            _trace.Add(_name);
            OnDraw?.Invoke();
        }

        public override void Update(in UpdateContext context) => _trace.Add("update " + _name);
    }
}
