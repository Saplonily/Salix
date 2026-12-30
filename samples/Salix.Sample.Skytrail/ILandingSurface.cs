using System.Numerics;
using Salix.Collision;
using Salix.EC;
using Salix.Rendering;

namespace Salix.Sample.Skytrail;

internal interface ILandingSurface
{
    void OnLand(Runner runner);
}
