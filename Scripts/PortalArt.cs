using Godot;

namespace Mori;

internal static class PortalArt
{
    internal readonly record struct Style(float Width,float Height,float Frame,float Depth,
        Color Masonry,Color Tint,Material? Material=null,float Opacity=.43f,float Glow=.22f,bool Available=true,
        float CrownRatio=1,string? View=null);

    // A picture of the place behind a gate (Assets/Plaza, made by --plaza-review --gate-views).
    private static readonly System.Collections.Generic.Dictionary<string,Texture2D?> views=new();
    internal static Texture2D? GateView(string area)
    {
        if(views.TryGetValue(area,out var known) && (known==null || GodotObject.IsInstanceValid(known)))return known;
        string path="res://Assets/Plaza/"+area+".jpg",file=ProjectSettings.GlobalizePath(path);Texture2D? picture=null;
        if(System.IO.File.Exists(file) && Image.LoadFromFile(file) is {} image && !image.IsEmpty()){image.GenerateMipmaps();picture=ImageTexture.CreateFromImage(image);}
        else if(ResourceLoader.Exists(path))picture=ResourceLoader.Load<Texture2D>(path);
        return views[area]=picture;
    }
    // The view in a gate is no window: the camera stays on the player's side of it (ThirdPersonCamera).
    internal const uint CameraLayer=1u<<19;
    internal static void Build(Node3D parent,Vector3 position,float yaw,string title,Style style)
    {
        var root=new Node3D{Name="Portal",Position=position,Rotation=new(0,yaw,0)};
        parent.AddChild(root);
        float radius=style.Width/2;
        float rise=radius*style.CrownRatio, spring=style.Height-rise;
        float ring=radius+style.Frame/2;
        float crown=rise+style.Frame/2;
        void Block(Vector3 at,Vector3 size,float angle,Color color)
        {
            var mesh=GardenArt.Shape(root,new BoxMesh(),at,size,color);
            mesh.Rotation=new(0,0,angle);
            if(style.Material!=null)mesh.MaterialOverride=style.Material;
            mesh.CreateConvexCollision();
        }
        foreach(int sign in new[]{-1,1})
        {
            Block(new(sign*ring,spring/2,0),new(style.Frame,spring,style.Depth),0,style.Masonry);
            Block(new(sign*(ring+.07f),.14f,0),new(style.Frame+.14f,.28f,style.Depth+.18f),0,style.Masonry.Darkened(.12f));
            Block(new(sign*ring,spring-.12f,0),new(style.Frame+.07f,.19f,style.Depth+.11f),0,style.Masonry.Lightened(.10f));
        }
        const int stones=15;
        for(int i=0;i<stones;i++)
        {
            float angle=(i+.5f)*Mathf.Pi/stones;
            float sine=Mathf.Sin(angle),cosine=Mathf.Cos(angle);
            var tangent=new Vector2(-ring*sine,crown*cosine);
            float normalAngle=Mathf.Atan2(-tangent.X,tangent.Y);
            Block(new(ring*cosine,spring+crown*sine,0),
                new(style.Frame,(tangent.Length()+style.Frame/2)*2*Mathf.Tan(Mathf.Pi/(2*stones)),style.Depth),normalAngle,
                style.Masonry.Darkened(.035f*(i%3)));
        }
        var material=new ShaderMaterial{Shader=new Shader{Code="""
            shader_type spatial;
            render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled;
            uniform vec4 tint : source_color;
            uniform float opacity;
            uniform float glow;
            uniform float crown;
            uniform sampler2D scene : source_color, filter_linear_mipmap, repeat_disable;
            uniform float shown = 0.0;
            void fragment() {
                vec2 p=vec2((UV.x-.5)*2.0,1.0-UV.y);
                float y=max(0.0,(p.y-(1.0-crown))/crown);
                float rim=length(vec2(p.x,y));
                float drift=sin(p.y*11.0+p.x*4.0-TIME*.65)*.5+.5;
                float edge=smoothstep(.8,.99,rim);
                ALBEDO=mix(tint.rgb,vec3(.67,.78,.69),.24*drift+edge*glow);
                ALPHA=opacity*(.54+.22*drift+.24*edge)*(1.0-smoothstep(.985,1.0,rim));
                if(shown>.5){
                    // The place behind the gate, seen as if through still water.
                    vec2 wave=vec2(sin(UV.y*26.0+TIME*1.3),cos(UV.x*21.0-TIME*1.1))*.0032*(.4+rim);
                    vec3 place=textureLod(scene,(UV-.5)*.965+.5+wave,.4).rgb;
                    float shine=smoothstep(.97,1.0,sin(p.y*2.2+p.x*1.4-TIME*.35)*.5+.5);
                    ALBEDO=mix(place,tint.rgb*1.25,smoothstep(.78,1.0,rim)*.75)+shine*.07;
                    ALPHA=1.0-smoothstep(.985,1.0,rim);
                }
            }
            """}};
        material.SetShaderParameter("tint",style.Tint);
        material.SetShaderParameter("opacity",style.Available ? style.Opacity : 0f);
        material.SetShaderParameter("glow",style.Glow);
        material.SetShaderParameter("crown",rise/style.Height);
        if(style.View!=null && GateView(style.View) is {} view){material.SetShaderParameter("scene",view);material.SetShaderParameter("shown",1f);}
        root.AddChild(new MeshInstance3D{Mesh=new QuadMesh{Size=new(style.Width,style.Height)},
            Position=new(0,style.Height/2,0),MaterialOverride=material,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off});
        var veil=new StaticBody3D{Name="CameraVeil",CollisionLayer=CameraLayer,CollisionMask=0,Position=new(0,style.Height/2,0)};
        veil.AddChild(new CollisionShape3D{Shape=new BoxShape3D{Size=new(style.Width+style.Frame,style.Height+style.Frame,.10f)}});root.AddChild(veil);
        root.AddChild(new Label3D{Text=title,Position=new(0,style.Height+style.Frame+.35f,0),
            Billboard=BaseMaterial3D.BillboardModeEnum.Enabled,FontSize=52,PixelSize=.009f,
            OutlineSize=10,Modulate=GardenArt.Cream,OutlineModulate=new("293e35")});
    }
}
