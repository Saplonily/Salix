using Salix.EC;

namespace Salix.Tests;

public sealed partial class ECTests
{
    private sealed class Spawn : Entity
    {
        private readonly string _name;
        private readonly List<string> _trace;

        internal Spawn(string name, List<string> trace)
        {
            _name = name;
            _trace = trace;
        }

        protected override void Added(Scene scene)
        {
            _trace.Add("+" + _name);
            if (_name == "A") scene.Add(new Spawn("C", _trace));
        }

        protected override void Awake(Scene scene)
        {
            _trace.Add($"{_name}:{scene.GetEntities<Spawn>().Count}");
            if (_name == "B") scene.Add(new Spawn("D", _trace));
        }
    }
}
