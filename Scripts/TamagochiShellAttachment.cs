using Godot;

namespace Mori;

internal static class TamagochiShellAttachment
{
    internal static Vector3 Size(bool top)=>top ? new(.36f,.36f,.36f) : new(.205f,.225f,.245f);
    internal static Node3D? Anchor(Node3D art,bool top)=>art.FindChild("HeadPivot",true,false) is Node3D head ? top ? head : head.GetParent<Node3D>() : null;
    internal static Transform3D Local(bool top)=>new(Basis.Identity,top ? new Vector3(0,.047f,-.012f) : new Vector3(0,.145f,-.005f));
    internal static Transform3D Target(Node3D art,bool top)=>(Anchor(art,top)?.GlobalTransform ?? art.GlobalTransform)*Local(top);
    internal static void Sync(Node3D art,bool top,GardenEggShellState? record)
    {
        var anchor=Anchor(art,top);if(anchor==null)return;
        string name=top ? "WornUpperShell" : "WornLowerShell";
        var existing=anchor.GetNodeOrNull<Node3D>(name);
        if(existing!=null && (record==null || existing.GetMeta("pair_id").AsString()!=record.Id))
        {anchor.RemoveChild(existing);existing.QueueFree();existing=null;}
        if(record==null || existing!=null)return;
        var node=new Node3D{Name=name,Transform=Local(top)};node.SetMeta("pair_id",record.Id);anchor.AddChild(node);
        node.AddChild(new MeshInstance3D{Name="ShellMesh",Mesh=GardenEggShell.Mesh(top,true),Scale=Size(top),MaterialOverride=GardenEgg.ShellMaterial(GardenEgg.Pigment(record.Color))});
        if(top)
        {
            // Continuous recessed lining prevents the original face showing through the
            // two real apertures. Its smaller radius remains inside the thick outer shell.
            node.AddChild(new MeshInstance3D{Name="EyeLining",Mesh=GardenEggShell.Lining,Scale=Size(true)*.975f,
                MaterialOverride=new StandardMaterial3D{AlbedoColor=new Color(.012f,.012f,.014f),ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded}});
        }
    }
}
