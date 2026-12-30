using System.Numerics;
using Salix.EC;
using Salix.Rendering;

namespace Salix.Sample.FlappyBird;

internal sealed class PipeSpawner : SceneComponent, IUpdate
{
    private const float Spacing = 232f;
    private const float MinimumGapTop = 70f;
    private const float MaximumGapTop = 350f;
    private readonly Random _random = new();
    private float _spawnDistance;

    public void Reset()
    {
        _spawnDistance = Spacing - 150f;
        Scene scene = Scene!;
        var pipes = scene.GetEntities<Pipe>();
        for (int index = pipes.Count - 1; index >= 0; index--)
        {
            scene.Remove(pipes[index]);
        }
    }

    public void Update(in UpdateContext context)
    {
        FlightScene flight = (FlightScene)Scene!;
        if (flight.State != GameState.Playing)
        {
            return;
        }

        float distance = FlightScene.ScrollSpeed * context.DeltaTimeF;
        _spawnDistance += distance;
        if (_spawnDistance >= Spacing)
        {
            _spawnDistance -= Spacing;
            float gapTop = MinimumGapTop + (float)_random.NextDouble() * (MaximumGapTop - MinimumGapTop);
            // A deferred addition misses this step's entity updates, so include the first scroll here.
            flight.Add(new Pipe { Position = new Vector2(FlightScene.DesignWidth + 20f - distance, gapTop) });
        }
    }
}
