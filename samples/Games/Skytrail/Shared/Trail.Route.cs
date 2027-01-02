using System.Numerics;

namespace Salix.Sample.Skytrail;

internal sealed partial class Trail
{
    public const int WorldWidth = ViewWidth * 3;
    public const int WorldHeight = ViewHeight * 3;

    private void Foothills()
    {
        Landing(0, 1026);
        Bridge(107, 970);
        Add(new Lantern(150, 970));
        Ledge(221, 929);
        Add(new Star(257, 909));
        Lift(330, 916);
        Island(566, 950);
        Add(new Checkpoint(609, 950, facing: 1));

        Bridge(696, 914);
        Add(new Lantern(735, 914));
        Spring(828, 942);
        HighBridge(930, 826);
        Add(new Star(971, 806));
        Ledge(1070, 865);
        Bridge(1194, 910);
        Add(new Lantern(1235, 910));
        Island(1332, 938);
        Add(new Checkpoint(1375, 938, facing: 1));

        Bridge(1460, 884);
        Add(new Star(1486, 864));
        Landing(1598, 942);
        Gate gate = Add(new Gate(1657, 942));
        Add(new PressurePlate(1519, 884, gate));
        Spring(1780, 906);
        HighBridge(1834, 782);
        Add(new Checkpoint(1875, 782, facing: -1));
    }

    private void Crossing()
    {
        Bridge(1694, 730);
        Add(new Lantern(1730, 730));
        Island(1560, 684);
        Add(new Star(1603, 664));
        Crumble(1432, 642);
        Crumble(1312, 626);
        Shelf(1175, 655);
        Add(new Checkpoint(1220, 655, facing: -1));

        Island(1024, 630);
        Add(new Lantern(1065, 630));
        HighBridge(954, 580);
        Add(new Star(1009, 560));
        Shelf(876, 660);
        Landing(694, 636);
        Gate gate = Add(new Gate(750, 636));
        Add(new PressurePlate(978, 580, gate));
        Add(new Checkpoint(716, 636, facing: -1));

        Lift(446, 598);
        Island(304, 628);
        Add(new Lantern(345, 628));
        Add(new Star(347, 608));
        Bridge(164, 576);
        Add(new Checkpoint(207, 576, facing: -1));
        Spring(62, 556);
        HighBridge(0, 434);
        Add(new Checkpoint(42, 434, facing: 1));
    }

    private void Summit()
    {
        Bridge(134, 384);
        Ledge(268, 332);
        Add(new Lantern(300, 332));
        Crumble(390, 292);
        Shelf(513, 246);
        Add(new Star(558, 226));

        Spring(660, 268);
        HighBridge(775, 148);
        Add(new Lantern(815, 148));
        Add(new Star(816, 128));
        Crumble(912, 192);
        Island(1045, 234);
        Add(new Checkpoint(1088, 234, facing: 1));

        Lift(1190, 205);
        Crumble(1430, 177);
        Island(1554, 246);
        Add(new Lantern(1588, 246));
        Add(new Star(1597, 226));
        HighBridge(1692, 194);
        Shelf(1828, 150);
        Add(_flag);
    }

    private void Landing(int x, int y) => Add(new Platform(x, y, 130, 54, Art.StartLedge, spriteTop: -8));
    private void Ledge(int x, int y) => Add(new Platform(x, y, 72, 32, Art.LowerLedge, spriteTop: -8));
    private void Island(int x, int y) => Add(new Platform(x, y, 86, 40, Art.UpperLedge, spriteTop: -8));
    private void Shelf(int x, int y) => Add(new Platform(x, y, 90, 26, Art.SummitLedge, spriteTop: -8));
    private void Bridge(int x, int y) => Add(new Platform(x, y, 86, 8, Art.LowBridge, oneWay: true));
    private void HighBridge(int x, int y) => Add(new Platform(x, y, 83, 8, Art.HighBridge, oneWay: true));
    private void Lift(int x, int y) => Add(new MovingPlatform(x, y, 72, 8, Art.Lift, travel: 124));
    private void Spring(int x, int y) => Add(new SpringPad(x, y, Art.Spring));
    private void Crumble(int x, int y) => Add(new CrumblingPlatform(x, y, Art.Crumble));
}
