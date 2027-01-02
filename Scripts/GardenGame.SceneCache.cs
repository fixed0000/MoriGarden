using System.Linq;
using Godot;

namespace Mori;

public partial class GardenGame
{
    private Node3D? indexedWorld;
    private GardenNodeIndex? gardenNodeIndex;

    // Most scene children are scenery. Keep typed snapshots of the few interactive
    // collections instead of repeatedly marshalling the whole scene across the native API.
    private sealed class GardenNodeIndex(Godot.Collections.Array<Node> nodes)
    {
        internal readonly GardenEgg[] Residents=nodes.OfType<GardenEgg>().ToArray();
        internal readonly FruitTree[] Trees=nodes.OfType<FruitTree>().ToArray();
        internal readonly GardenFlower[] Flowers=nodes.OfType<GardenFlower>().ToArray();
        internal readonly ToyCar[] Toys=nodes.OfType<ToyCar>().ToArray();
        internal readonly TrainingAnimal[] Animals=nodes.OfType<TrainingAnimal>().ToArray();
        internal readonly GardenEggShell[] ShellPairs=nodes.OfType<GardenEggShell>().ToArray();
        internal readonly EggShellBody[] Shells=nodes.OfType<GardenEggShell>()
            .SelectMany(pair=>pair.GetChildren().OfType<EggShellBody>()).ToArray();
    }

    private GardenNodeIndex CurrentGardenNodes
    {
        get
        {
            if (indexedWorld!=world)
            {
                if (GodotObject.IsInstanceValid(indexedWorld)) indexedWorld!.ChildOrderChanged-=InvalidateGardenNodes;
                indexedWorld=world;
                indexedWorld.ChildOrderChanged+=InvalidateGardenNodes;
                InvalidateGardenNodes();
            }
            return gardenNodeIndex ??= new GardenNodeIndex(world.GetChildren());
        }
    }

    private void InvalidateGardenNodes() => gardenNodeIndex=null;
    private GardenEgg[] GardenResidents => CurrentGardenNodes.Residents;
    private FruitTree[] GardenTrees => CurrentGardenNodes.Trees;
    private GardenFlower[] GardenFlowers => CurrentGardenNodes.Flowers;
    private ToyCar[] GardenToys => CurrentGardenNodes.Toys;
    private TrainingAnimal[] GardenAnimals => CurrentGardenNodes.Animals;
    private GardenEggShell[] GardenShellPairs => CurrentGardenNodes.ShellPairs;

    private Label fpsLabel=null!;
    private double fpsRefresh;

    private void BuildFpsCounter(CanvasLayer layer)
    {
        fpsLabel=new Label
        {
            MouseFilter=Control.MouseFilterEnum.Ignore,
            HorizontalAlignment=HorizontalAlignment.Right,
            Text="-- FPS",
        };
        layer.AddChild(fpsLabel);
        fpsLabel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight);
        fpsLabel.OffsetLeft=-115;
        fpsLabel.OffsetRight=-15;
        fpsLabel.OffsetTop=10;
        fpsLabel.OffsetBottom=33;
        fpsLabel.AddThemeFontSizeOverride("font_size",14);
        fpsLabel.AddThemeColorOverride("font_color",Colors.White);
        fpsLabel.AddThemeColorOverride("font_outline_color",Colors.Black);
        fpsLabel.AddThemeConstantOverride("outline_size",5);
    }

    private void UpdateFpsCounter(double dt)
    {
        fpsRefresh-=dt;
        if (fpsLabel==null || fpsRefresh>0) return;
        fpsRefresh=.5;
        fpsLabel.Text=$"{Engine.GetFramesPerSecond()} FPS";
    }
}
