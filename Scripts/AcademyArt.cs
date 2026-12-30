using Godot;

namespace Mori;

// G.3A Tamagochi Academy: a compact timber school reached from Garden Plaza. South to north: the entrance
// with the plaza arch, a small hall (benches, notice board, the class desk where pupils are left and taken,
// the doctor's office of G.3B on the west, a spare room on the east), and the classroom: four Tamagochi-sized seats facing the teacher and the board, with an
// observation bench at the back. Warm wood, plants and daylight through the windows and the open roof
// beams; furniture is built for Tamagochi height (a Tamagochi is about half a metre tall).
internal static class AcademyArt
{
    internal static readonly Vector3 ExitGate=new(0,0,-9.3f);
    internal static readonly Vector3 ClassDesk=new(2.35f,0,-4.6f);
    internal static readonly Vector3 TeacherSpot=new(0,0,6.15f);
    internal static readonly Vector3 ObservationSpot=new(-3.6f,0,.15f);
    internal static readonly Vector3 ObserveEye=new(0,2.35f,-.05f), ObserveTarget=new(0,.45f,5.0f);
    internal static readonly Vector3[] Seats={new(-2.25f,0,3.25f),new(-.75f,0,3.25f),new(.75f,0,3.25f),new(2.25f,0,3.25f)};
    internal const float SeatHeight=.07f;
    // G.3B Health Center in the west room (door at z −5.05). G.4: the doctor works from a raised step
    // behind an exam table (head at the height of the player's hands, no scaled-up model); the player
    // stands on the mat in front of the table and hands the Tamagochi over onto it.
    internal static readonly Vector3 DoctorDesk=new(-5.55f,0,-1.85f), DoctorSpot=new(-5.55f,DoctorStep,-2.6f),
        ExamSpot=new(-5.55f,0,-4.15f), ExamTable=new(-5.55f,0,-3.3f), ExamPatient=new(-5.55f,ExamTableTop,-3.18f);
    internal const float DoctorStep=.66f, ExamTableTop=.56f;
    internal static readonly Vector3 ExamEye=new(-4.35f,1.42f,-3.95f), ExamTarget=new(-5.6f,.86f,-2.95f);
    // G.4: the class desk's assistant stands on a step behind the desk; a handed pupil waits on the desk top.
    internal static readonly Vector3 DeskStaff=ClassDesk+new Vector3(0,DeskStep,.75f), DeskDrop=ClassDesk+new Vector3(.25f,.90f,.05f), DeskExit=ClassDesk+new Vector3(-1.10f,0,.80f);
    // The way of a new pupil from the desk through the doorway into the class.
    internal static readonly Vector3 ClassDoor=new(0,0,-1.25f), ClassInside=new(0,0,.6f);
    internal const float DeskStep=.40f;
    internal static readonly Color Oak=new("8a6a4c"), Honey=new("c99a62"), Cream=new("f4e6c6"), Plank=new("b88a5a"), Moss=new("6f8f58");

    internal static void Build(Node3D root)
    {
        Color wall=new("e9d6b2"), trim=new("6d5139"), board=new("2f4a3f"), cushion=new("d98c6a");
        MeshInstance3D Box(Vector3 at,Vector3 size,Color color,bool solid=false)
        {
            var mesh=GardenArt.Shape(root,new BoxMesh(),at,size,color);
            if(solid)ZoneArt.Solid(root,at,size);
            // Furniture is not a staircase: whatever is low enough to be stepped or jumped on is closed above as well.
            if(solid && at.Y+size.Y/2<1.6f)Barrier.Box(root,at with { Y=0 },new(size.X,size.Z));
            return mesh;
        }
        // Fixed signs face -Z by default (yaw π), the way a visitor coming in from the entrance reads them.
        void Label(string text,Vector3 at,int size=46,Color? color=null,float yaw=Mathf.Pi,string? name=null,bool billboard=false)
        {
            var label=new Label3D{Text=text,Position=at,FontSize=size,PixelSize=.006f,OutlineSize=8,Modulate=color ?? GardenArt.Cream,
                OutlineModulate=new("3b2c1f"),Rotation=new(0,billboard ? 0 : yaw,0),
                Billboard=billboard ? BaseMaterial3D.BillboardModeEnum.Enabled : BaseMaterial3D.BillboardModeEnum.Disabled};
            if(name!=null)label.Name=name;
            root.AddChild(label);
        }

        // ---- Floor: a ground slab and warm planks ----
        ZoneArt.Solid(root,new(0,-.25f,0),new(40,.5f,40));
        GardenArt.Shape(root,new PlaneMesh{Size=new(40,40)},new(0,-.01f,0),Vector3.One,new("7f9a6a"));
        for(int i=0;i<14;i++)
            Box(new(-6.5f+i,.006f,-.5f),new(.98f,.012f,19.6f),Plank.Darkened(.04f*(i%3)));
        Box(new(0,.014f,4.3f),new(7.2f,.01f,4.6f),new("c9b07e"));             // classroom rug
        Box(new(0,.014f,-8.2f),new(2.6f,.01f,1.6f),new("9c5a3c"));             // doormat

        // ---- Outer walls: timber frame, cream panels, windows in the classroom ----
        const float height=3.1f;
        foreach(int side in new[]{-1,1})
        {
            // Hall part of the side walls (solid), classroom part with two windows each.
            Box(new(side*7.1f,height/2,-5.8f),new(.25f,height,9.0f),wall,true);
            foreach(var (z0,z1) in new[]{(-1.3f,.4f),(2.6f,3.6f),(5.8f,9.3f)})
                Box(new(side*7.1f,height/2,(z0+z1)/2),new(.25f,height,z1-z0),wall,true);
            foreach(var (z0,z1) in new[]{(.4f,2.6f),(3.6f,5.8f)})
            {
                float mid=(z0+z1)/2,len=z1-z0;
                Box(new(side*7.1f,.45f,mid),new(.25f,.9f,len),wall,true);                // sill wall
                Box(new(side*7.1f,2.8f,mid),new(.25f,.6f,len),wall,true);                // lintel
                ZoneArt.Solid(root,new(side*7.1f,1.7f,mid),new(.25f,1.6f,len));          // glass blocks walking
                var glass=GardenArt.Shape(root,new BoxMesh(),new(side*7.1f,1.7f,mid),new(.04f,1.6f,len),new Color(.78f,.9f,.92f));
                glass.MaterialOverride=new StandardMaterial3D{AlbedoColor=new Color(.82f,.93f,.95f,.22f),Transparency=BaseMaterial3D.TransparencyEnum.Alpha,Roughness=.05f};
                glass.CastShadow=GeometryInstance3D.ShadowCastingSetting.Off;
                Box(new(side*7.02f,1.7f,mid),new(.08f,1.6f,.06f),trim);                   // mullion
                Box(new(side*6.95f,.92f,mid),new(.2f,.05f,len),Honey);                    // window board
                Box(new(side*6.85f,1.02f,mid-len/4),new(.18f,.18f,.18f),new("b5674b"));   // flower pot
                GardenArt.Shape(root,new SphereMesh{Radius=.13f,Height=.22f},new(side*6.85f,1.19f,mid-len/4),Vector3.One,Moss);
            }
        }
        Box(new(0,height/2,9.35f),new(14.4f,height,.25f),wall,true);                        // north wall
        foreach(int side in new[]{-1,1})Box(new(side*4.3f,height/2,-10.35f),new(5.6f,height,.25f),wall,true); // south wall around the entrance
        Box(new(0,2.75f,-10.35f),new(3.0f,.7f,.25f),wall,true);
        // Timber posts, a top beam all round and roof beams: daylight falls between them.
        foreach(int side in new[]{-1,1})
            foreach(float z in new[]{-10.2f,-6f,-1.25f,2.6f,5.8f,9.2f})Box(new(side*7.0f,height/2,z),new(.3f,height,.3f),trim);
        foreach(int side in new[]{-1,1}){Box(new(side*7.05f,height+.1f,-.5f),new(.4f,.2f,20),trim);}
        Box(new(0,height+.1f,9.3f),new(14.4f,.2f,.4f),trim);Box(new(0,height+.1f,-10.3f),new(14.4f,.2f,.4f),trim);
        for(float z=-8.5f;z<=8.6f;z+=2.15f)Box(new(0,height+.18f,z),new(14.2f,.16f,.22f),Oak);
        foreach(float x in new[]{-3.5f,3.5f})Box(new(x,height+.3f,-.5f),new(.2f,.14f,19.6f),Oak);

        // ---- Entrance: the arch back to Garden Plaza, plants, the school name ----
        ZoneArt.Portal(root,ExitGate,"GARDEN PLAZA",new("a48a68"),1.05f);
        foreach(int side in new[]{-1,1})Plant(root,new(side*2.3f,0,-8.9f),1.1f);
        Label("TAMAGOCHI ACADEMY",new(0,2.72f,-1.4f),64,new("ffe7b0"),Mathf.Pi,"AcademySign");

        // ---- Hall: benches, notice board, two rooms for later stages ----
        foreach(int side in new[]{-1,1})
        {
            // Partitions of the side rooms (west: the doctor's office of G.3B; east: a spare room).
            Box(new(side*4.05f,height/2,-8.0f),new(.2f,height,4.6f),wall,true);
            Box(new(side*4.05f,height/2,-2.825f),new(.2f,height,3.15f),wall,true);
            Box(new(side*4.05f,2.75f,-5.05f),new(.2f,.7f,1.3f),wall,true);
            if(side>0)
            {
                Box(new(side*4.05f,1.2f,-5.05f),new(.12f,2.4f,1.3f),new("8e6a49"),true);   // closed door (spare room)
                GardenArt.Cylinder(root,new(side*3.97f,1.15f,-4.6f),.04f,.05f,new("e2c27a")).RotationDegrees=new(0,0,90);
            }
            else
            {
                // G.3B: the doctor's door stands open, swung back against the room's inner wall.
                Box(new(-4.7f,1.2f,-5.68f),new(1.3f,2.4f,.12f),new("8e6a49"),true);
                GardenArt.Cylinder(root,new(-5.25f,1.15f,-5.6f),.04f,.05f,new("e2c27a")).RotationDegrees=new(90,0,0);
            }
            Box(new(side*5.55f,.015f,-5.5f),new(2.8f,.01f,8.6f),new(side<0 ? "c7b48f" : "a98a64"));      // room floors (west: Health Center)
            // Benches along the hall.
            Box(new(side*3.3f,.24f,-7.4f),new(.55f,.08f,1.8f),Honey,true);
            foreach(float dz in new[]{-.75f,.75f})Box(new(side*3.3f,.11f,-7.4f+dz),new(.45f,.22f,.08f),trim);
        }
        Label("Doctor's Office",new(-3.9f,2.25f,-5.05f),34,new("fff3d6"),Mathf.Pi/2,"DoctorSign");
        Label("Open · Health Center",new(-3.9f,1.95f,-5.05f),26,new("d7f0c8"),Mathf.Pi/2);
        BuildHealthCenter(root,Box,Label);
        Box(new(3.92f,1.55f,-2.9f),new(.06f,.9f,1.3f),new("c8a774"));                    // notice board
        Label("Lesson board",new(3.87f,1.88f,-2.9f),24,new("3b2c1f"),-Mathf.Pi/2);
        Label("",new(3.87f,1.55f,-2.9f),20,new("3b2c1f"),-Mathf.Pi/2,"HallSchedule");
        Plant(root,new(-3.4f,0,-1.8f),.9f);Plant(root,new(3.4f,0,-1.8f),.9f);

        // ---- Partition between the hall and the classroom, with a wide doorway ----
        foreach(int side in new[]{-1,1})Box(new(side*4.25f,height/2,-1.25f),new(5.5f,height,.2f),wall,true);
        Box(new(0,2.75f,-1.25f),new(3.0f,.7f,.2f),wall,true);
        foreach(int side in new[]{-1,1})Box(new(side*1.5f,1.2f,-1.25f),new(.18f,2.4f,.3f),trim);

        // ---- Class desk (leave / take pupils, current lesson) ----
        Box(ClassDesk+new Vector3(0,.42f,0),new(1.5f,.84f,.7f),Oak,true);
        Box(ClassDesk+new Vector3(0,.87f,0),new(1.6f,.06f,.8f),Honey);
        Box(ClassDesk+new Vector3(-.45f,.98f,-.05f),new(.32f,.16f,.24f),new("e7d3a6"));  // register book
        GardenArt.Cylinder(root,ClassDesk+new Vector3(.45f,.95f,0),.06f,.1f,new("d9a441"));  // bell
        Label("CLASS DESK",ClassDesk+new Vector3(0,1.55f,0),40,new("ffe7b0"),billboard:true);
        // G.4: the assistant's step behind the desk (Tamagochi height: its head at the player's hands).
        Box(new(DeskStaff.X,DeskStep/2,DeskStaff.Z),new(.8f,DeskStep,.55f),Oak,true);
        Box(new(DeskStaff.X,DeskStep+.015f,DeskStaff.Z),new(.84f,.03f,.59f),Honey);

        // ---- Classroom: board, teacher's lectern, four seats, shelves, observation bench ----
        Box(new(0,1.55f,9.17f),new(4.6f,1.5f,.08f),board);
        Box(new(0,.78f,9.12f),new(4.8f,.06f,.18f),Honey);
        Label("",new(0,1.75f,9.1f),40,new("f5f0dc"),Mathf.Pi,"LessonBoard");
        Label("",new(0,1.25f,9.1f),28,new("cfe3d2"),Mathf.Pi,"LessonClock");
        Box(TeacherSpot+new Vector3(.95f,.32f,.15f),new(.5f,.64f,.38f),Oak,true);        // lectern
        Box(TeacherSpot+new Vector3(.95f,.66f,.12f),new(.58f,.05f,.46f),Honey);
        for(int i=0;i<Seats.Length;i++)
        {
            var seat=Seats[i];
            GardenArt.Cylinder(root,seat+Vector3.Up*.035f,.23f,.07f,cushion.Darkened(.06f*(i%2)));
            Box(seat+new Vector3(0,.17f,.42f),new(.56f,.04f,.3f),Honey,true);           // little desk
            foreach(int side in new[]{-1,1})Box(seat+new Vector3(side*.23f,.08f,.42f),new(.05f,.16f,.26f),trim);
            Barrier.Box(root,seat+new Vector3(0,0,.17f),new(.60f,.80f));                       // cushion and desk are one place
        }
        foreach(int side in new[]{-1,1})
        {
            Box(new(side*5.9f,.6f,8.6f),new(1.6f,1.2f,.45f),Oak,true);                  // shelves
            for(int row=0;row<3;row++)Box(new(side*5.9f,.25f+row*.38f,8.42f),new(1.5f,.03f,.08f),Honey);
            for(int book=0;book<6;book++)
                Box(new(side*5.9f-.55f+book*.21f,.42f+(book%2)*.38f,8.55f),new(.12f,.26f,.22f),new Color[]{new("b75d48"),new("5d8a6a"),new("d1a64d"),new("5f6f9e")}[book%4]);
            Plant(root,new(side*6.2f,0,6.9f),1.0f);
        }
        // The flute of the first lesson on its stand by the board.
        Box(new(-1.7f,.5f,8.75f),new(.08f,1.0f,.08f),trim);
        var flute=GardenArt.Cylinder(root,new(-1.7f,1.02f,8.72f),.03f,.42f,new("d8c9a3"));flute.RotationDegrees=new(0,0,90);
        // Observation bench at the back: watching never disturbs the lesson.
        Box(ObservationSpot+new Vector3(0,.26f,-.55f),new(2.4f,.08f,.5f),Honey,true);
        foreach(int side in new[]{-1,1})Box(ObservationSpot+new Vector3(side*1.0f,.12f,-.55f),new(.1f,.24f,.42f),trim);
        Label("Observe class",ObservationSpot+new Vector3(0,.9f,-.6f),24,new("ffe7b0"),billboard:true);

        // ---- Warm light ----
        foreach(var at in new[]{new Vector3(-3.5f,2.6f,4.5f),new Vector3(3.5f,2.6f,4.5f),new Vector3(0,2.6f,-4.5f),new Vector3(0,2.6f,7.5f)})
            root.AddChild(new OmniLight3D{Position=at,LightColor=new("ffd9a0"),LightEnergy=.55f,OmniRange=7});
    }

    // G.3B: the inside of the doctor's office (the room and its walls are the G.3A layout).
    private static void BuildHealthCenter(Node3D root,System.Func<Vector3,Vector3,Color,bool,MeshInstance3D> box,
        System.Action<string,Vector3,int,Color?,float,string?,bool> label)
    {
        Color white=new("f6f2ea"), mint=new("9fd3c0"), red=new("d9534f"), wood=Oak;
        // Doctor's desk at the north end, Tamagochi height, with a chart folder, a jar and a lamp.
        box(DoctorDesk+new Vector3(0,.3f,0),new(1.6f,.6f,.62f),wood,true);
        Barrier.Box(root,DoctorDesk+new Vector3(1.1f,0,0),new(.6f,.62f)); // the slit beside the wall is exactly as wide as the hero, who got stuck in it
        box(DoctorDesk+new Vector3(0,.62f,0),new(1.7f,.05f,.7f),Honey,false);
        box(DoctorDesk+new Vector3(-.45f,.68f,-.05f),new(.36f,.05f,.26f),mint,false);                 // medical chart folder
        GardenArt.Cylinder(root,DoctorDesk+new Vector3(.25f,.74f,.05f),.07f,.18f,new("e9c46a"));      // honey syrup jar
        GardenArt.Cylinder(root,DoctorDesk+new Vector3(.6f,.86f,.08f),.02f,.42f,wood);                // lamp stem
        GardenArt.Shape(root,new SphereMesh{Radius=.09f,Height=.12f},DoctorDesk+new Vector3(.6f,1.1f,.08f),Vector3.One,new("ffe1a8"));
        // Exam mat: where the player stands to hand the Tamagochi over onto the table.
        GardenArt.Cylinder(root,ExamSpot+Vector3.Up*.02f,.55f,.02f,mint);
        box(ExamSpot+new Vector3(0,.035f,0),new(.42f,.01f,.12f),white,false);
        box(ExamSpot+new Vector3(0,.035f,0),new(.12f,.01f,.42f),white,false);
        label("Exam spot",ExamSpot+new Vector3(0,.55f,-.7f),22,new Color("ffe7b0"),0,"ExamSpotLabel",true);
        // G.4: the exam table (the patient sits or stands on it, within the doctor's reach) and the
        // doctor's raised step behind it.
        box(ExamTable+new Vector3(0,(ExamTableTop-.04f)/2,0),new(.95f,ExamTableTop-.04f,.62f),wood,true);
        box(ExamTable+new Vector3(0,ExamTableTop-.02f,0),new(1.0f,.04f,.68f),white,false);
        box(ExamTable+new Vector3(0,ExamTableTop+.005f,.04f),new(.7f,.012f,.42f),mint,false);              // exam pad
        box(new(DoctorSpot.X,DoctorStep/2,DoctorSpot.Z),new(.92f,DoctorStep,.56f),wood,true);
        box(new(DoctorSpot.X,DoctorStep+.012f,DoctorSpot.Z),new(.96f,.024f,.6f),Honey,false);
        box(new(DoctorSpot.X+.62f,DoctorStep/4,DoctorSpot.Z+.1f),new(.32f,DoctorStep/2,.36f),wood,true);                // a little stair
        // Medicine cabinet on the west wall, a rest cot and a height board in the south part.
        box(new(-6.72f,.75f,-6.2f),new(.42f,1.5f,1.1f),white,true);
        box(new(-6.5f,1.05f,-6.2f),new(.04f,.36f,.36f),red,false);
        box(new(-6.5f,1.05f,-6.2f),new(.04f,.12f,.36f),white,false);
        box(new(-6.5f,1.05f,-6.2f),new(.045f,.36f,.12f),red,false);
        for(int shelf=0;shelf<3;shelf++)
            for(int jar=0;jar<3;jar++)
                GardenArt.Cylinder(root,new(-6.5f,.28f+shelf*.32f,-6.55f+jar*.35f),.05f,.13f,new Color[]{new("f4a261"),new("8ecae6"),new("b5e48c")}[(shelf+jar)%3]);
        box(new(-6.25f,.22f,-8.6f),new(.9f,.44f,1.9f),wood,true);                                    // cot
        box(new(-6.25f,.47f,-8.6f),new(.85f,.08f,1.85f),white,false);
        box(new(-6.25f,.55f,-9.3f),new(.6f,.1f,.32f),new("e8dccb"),false);                             // pillow
        box(new(-6.85f,1.1f,-3.6f),new(.06f,1.6f,.3f),Honey,false);                                     // height board
        for(int mark=0;mark<6;mark++)box(new(-6.81f,.45f+mark*.25f,-3.6f),new(.02f,.015f,.18f),wood,false);
        AcademyArt.Plant(root,new(-6.55f,0,-4.9f),.8f);
        label("HEALTH CENTER",new(-5.55f,2.4f,-1.45f),42,new Color("d7f0c8"),Mathf.Pi,"HealthCenterSign",false);
        root.AddChild(new OmniLight3D{Position=new(-5.5f,2.5f,-4.6f),LightColor=new("fff1d6"),LightEnergy=.6f,OmniRange=5.5f});
    }

    internal static void Plant(Node3D root,Vector3 at,float scale)
    {
        GardenArt.Cylinder(root,at+Vector3.Up*.2f*scale,.22f*scale,.4f*scale,new("a5674a")).CreateConvexCollision();
        Barrier.Round(root,at,.24f*scale);
        for(int leaf=0;leaf<7;leaf++)
        {
            float angle=leaf*Mathf.Tau/7;
            var foliage=GardenArt.Shape(root,new SphereMesh{RadialSegments=10,Rings=5},
                at+new Vector3(Mathf.Cos(angle)*.14f*scale,(.55f+leaf%3*.1f)*scale,Mathf.Sin(angle)*.14f*scale),
                new Vector3(.2f,.5f,.15f)*scale,Moss.Lightened(.05f*(leaf%3)));
            foliage.Rotation=new(.4f,angle,.3f);
        }
    }
}
