using System;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Mori;

// The hero and the heroine are two people for every Pet.
internal static class CharacterChecks
{
    internal static void Run(Action<bool,string> check)
    {
        string before=GameContext.ActiveCharacter;const string Hero=GameCharacters.Hero,Heroine=GameCharacters.Heroine;
        try
        {
            GameContext.Activate(Hero);
            PetState Pet(){var p=new PetState{Energy=80,Fullness=60,Joy=50,Personality=new()};p.History.LastArea="garden";p.History.Seconds=1000;return p;}
            check(GameCharacters.All.Select(c=>c.Id).Distinct().Count()==GameCharacters.All.Count && GameCharacters.All.All(c=>c.Id!=GameCharacters.Shared && DiscoveryMemory.ValidId(c.Id)) && Hero=="hero" && Heroine=="heroine","every playable character has a permanent id of its own");
            check(GameCharacters.Checked("player")==Hero && GameCharacters.Checked(null)==Hero && GameCharacters.Checked("heroine")==Heroine,"an old choice of the hero is still the hero");

            // Care by one person stays with that person.
            var pet=Pet();for(int i=0;i<30;i++)pet.Pet();
            check(pet.Bond==30 && pet.RelationshipWith()>11 && pet.TrustIn()>5 && pet.FamiliarityWith()==30 && pet.Tie()!.Good==30 && pet.Tie()!.Bad==0,"the hero earns bond, affection, trust, familiarity and good moments");
            check(pet.Tie(Heroine)==null && pet.AttitudeTo(Heroine)==CharacterAttitude.Stranger && pet.NewFace(Heroine),"the heroine is still a stranger to it");
            string hero=JsonSerializer.Serialize(pet.Tie(Hero));float liking=pet.RelationshipWith(Hero);
            GameContext.Activate(Heroine);
            check(pet.Bond==0 && pet.RelationshipWith()==0 && !pet.RespondsToCall && pet.RespondsTo(Hero),"switching the character carries nothing over");
            for(int i=0;i<25;i++){pet.Upset(TamagochiUpset.Thrown,"throw-"+i);}
            check(pet.WaryOf(Heroine) && pet.TrustIn(Heroine)<-40 && pet.Tie(Heroine)!.Bad==25 && !pet.RespondsToCall,"rough hands make it wary of the heroine");
            check(JsonSerializer.Serialize(pet.Tie(Hero))==hero && pet.RelationshipWith(Hero)==liking && pet.AttitudeTo(Hero)==CharacterAttitude.Friend && pet.RespondsTo(Hero),"and it loves the hero as before");
            // Personal memories.
            check(pet.MemoriesOf(Hero).Any(e=>e.Valence>0 && e.Description.Contains("the hero.")) && pet.MemoriesOf(Hero).All(e=>e.Valence>0) && pet.MemoriesOf(Heroine).Any(e=>e.Valence<0 && e.Description.Contains("the heroine")) && !pet.SharedMemories().Any(),"each person has memories of their own");
            check(pet.MemoriesOf(Heroine).Count(e=>e.Kind==TamagochiMemoryKind.Introduction)==1 && !pet.MemoriesOf(Hero).Any(e=>e.Kind==TamagochiMemoryKind.Introduction),"meeting the second person is remembered once");
            // Reactions.
            var held=Pet();held.SetBond(60,Hero);held.CharacterRelationships[Hero]=70;held.CharacterTies[Heroine]=new(){Trust=-60,Familiarity=30};held.CharacterRelationships[Heroine]=-40;
            GameContext.Activate(Hero);var good=TamagochiExpressiveness.HeldReaction(held);GameContext.Activate(Heroine);var ill=TamagochiExpressiveness.HeldReaction(held);
            check(good.Face==TamagochiExpression.Happy && ill.Face is TamagochiExpression.Annoyed or TamagochiExpression.Afraid,"it smiles in the hero's arms and not in the heroine's");
            check(Enumerable.Range(0,40).All(i=>TamagochiPastimePlan.Answer(held,i/40d,Heroine) is CallAnswer.Shrug or CallAnswer.LookUp) && Enumerable.Range(0,40).Any(i=>TamagochiPastimePlan.Answer(held,i/40d,Hero) is CallAnswer.Jump or CallAnswer.Nuzzle),"it answers the call of each in its own way");
            float joy=held.Joy;int bond=held.Bond;held.Pet();float little=held.Joy-joy;GameContext.Activate(Hero);joy=held.Joy;held.Pet();
            check(little is >0 and <4 && held.Joy-joy>10 && held.BondWith(Heroine)==bond && held.BondWith(Hero)==61,"being stroked by somebody it is wary of is no treat, but helps a little");
            GameContext.Activate(Heroine);int strokes=0;for(;held.WaryOf(Heroine) && strokes<2000;strokes++)held.Pet();
            check(strokes is >20 and <400,"patience wins its trust back: "+strokes);
            var caller=Pet();caller.SetBond(40,Heroine);caller.CharacterTies[Heroine].Trust=-30;check(caller.WaryOf(Heroine) && caller.RespondsTo(Heroine),"a wary Pet that is used to somebody still comes");
            caller.CharacterTies[Heroine].Trust=-60;check(!caller.RespondsTo(Heroine),"one that has lost all trust does not");
            // Presents of other Pets are no business of the player's.
            var gift=Pet();gift.ReceiveFavoriteGift("resident-1");check(gift.CharacterTies.Count==0 && gift.RelationshipWith("resident-1")==1,"a present from another Pet is no bond with the player");
            gift.FeedBite(true);check(gift.Bond==0 && gift.Care==1,"fruit it finds itself ties it to nobody");gift.FeedBite(true,giver:Hero);check(gift.BondWith(Hero)==1 && gift.BondWith(Heroine)==0,"a given meal ties it to the giver, whoever the player is now");

            // Saves.
            string json=JsonSerializer.Serialize(pet);var again=JsonSerializer.Deserialize<PetState>(json)!;again.Validate();
            check(!json.Contains("\"Bond\":30,\"Character") && again.BondWith(Hero)==30 && again.TrustIn(Heroine)==pet.TrustIn(Heroine) && again.RelationshipWith(Heroine)==pet.RelationshipWith(Heroine) && again.MemoriesOf(Heroine).Count()==pet.MemoriesOf(Heroine).Count(),"a save keeps both apart");
            foreach(string now in new[]{Hero,Heroine})
            {
                GameContext.Activate(now);string other=now==Hero ? Heroine : Hero;
                var old=JsonNode.Parse(JsonSerializer.Serialize(new PetState{Name="Old"}))!.AsObject();old.Remove("CharacterTies");old["Bond"]=77;old["CharacterRelationships"]=new JsonObject{["player"]=44.5f,["resident-1"]=3};
                old["History"]=JsonSerializer.SerializeToNode(new TamagochiMemory{Seconds=900,LastArea="garden",Events={new(){Kind=TamagochiMemoryKind.Pleasant,Source="player-care",Area="garden",Description="Enjoyed spending time with you.",Participants=new[]{"player"},Valence=.6f,Importance=.45f,LastAt=500}}});
                var child=old.DeepClone().AsObject();child["Name"]="Child";child["Bond"]=5;child["CharacterRelationships"]=new JsonObject{["player"]=-30};
                old["GardenEggs"]=new JsonArray(new JsonObject{["Id"]="resident-1",["Hatched"]=true,["Tamagochi"]=child});
                old=JsonNode.Parse(old.ToJsonString())!.AsObject();SaveIntegrity.Prepare(old);var read=old.Deserialize<PetState>()!;SaveIntegrity.Validate(read);var kid=read.GardenEggs[0].Tamagochi!;
                check(read.BondWith(now)==77 && Math.Abs(read.RelationshipWith(now)-44.5f)<.001f && read.TrustIn(now)>40 && read.FamiliarityWith(now)==100 && read.RelationshipWith("resident-1")==3,$"an old save gives what was earned to the one who plays now: {now}");
                check(read.Tie(other)==null && read.RelationshipWith(other)==0 && !read.CharacterRelationships.ContainsKey("player"),"and nothing of it to the other: "+other);
                check(kid.BondWith(now)==5 && kid.WaryOf(now) && kid.Tie(other)==null,"the same for every resident");
                check(read.SharedMemories().Count()==1 && !read.MemoriesOf(now).Any() && !read.MemoriesOf(other).Any(),"a memory without a known author stays shared");
                GameContext.Activate(other);var second=JsonNode.Parse(JsonSerializer.Serialize(read))!.AsObject();SaveIntegrity.Prepare(second);var twice=second.Deserialize<PetState>()!;
                check(twice.BondWith(now)==77 && twice.Tie(other)==null,"once moved, the next start as the other one changes nothing");
            }
            // Four more.
            var more=Enumerable.Range(1,4).Select(i=>new GameCharacter("guest-"+i,"Guest "+i,"guest "+i,"res://Assets/hero-boy.glb")).ToArray();
            try
            {
                foreach(var person in more)GameCharacters.Add(person);var many=Pet();int n=1;
                foreach(var person in GameCharacters.All){GameContext.Activate(person.Id);for(int i=0;i<n;i++)many.Pet();n+=3;}
                check(GameCharacters.All.Count==6 && many.CharacterTies.Count==6 && GameCharacters.All.Select((p,i)=>many.BondWith(p.Id)==1+3*i).All(x=>x),"four more people need nothing but their line in the list");
            }
            finally{foreach(var person in more)GameCharacters.Remove(person.Id);}
            check(GameCharacters.All.Count==2,"the list holds the hero and the heroine");
            // The editor.
            GameContext.Activate(Hero);var edited=Pet();edited.SetBond(10,Hero);
            TamagochiEditorCharacters.Apply(edited,JsonNode.Parse("""{"heroine":{"bond":55,"affection":-12.5,"trust":33,"familiarity":80,"good":4,"bad":9}}""")!.AsObject());
            check(edited.BondWith(Heroine)==55 && edited.RelationshipWith(Heroine)==-12.5f && edited.Tie(Heroine) is {Trust:33,Familiarity:80,Good:4,Bad:9} && edited.BondWith(Hero)==10 && edited.TrustIn(Hero)==0,"the editor changes one person only");
            string kept=JsonSerializer.Serialize(edited.CharacterTies);int refused=0;
            foreach(string bad in new[]{"""{"player":{"bond":1}}""","""{"hero":{"bond":-1}}""","""{"hero":{"bond":1.5}}""","""{"hero":{"trust":101}}""","""{"hero":{"familiarity":-1}}""","""{"hero":{"bond":3,"affection":500}}""","""{"hero":{"love":1}}""","""{"hero":{}}"""})
                try{TamagochiEditorCharacters.Apply(edited,JsonNode.Parse(bad)!.AsObject());}catch(ArgumentException){refused++;}
            check(refused==8 && JsonSerializer.Serialize(edited.CharacterTies)==kept,"a wrong edit changes nothing");
            var shown=JsonSerializer.SerializeToNode(TamagochiEditorCharacters.Capture(edited))!.AsArray();
            check(shown.Count==2 && shown[0]!["active"]!.GetValue<bool>() && shown[1]!["bond"]!.GetValue<int>()==55 && shown[1]!["attitude"]!.GetValue<string>()=="Friend","the editor sees each of them");
        }
        finally{GameContext.Activate(before);}
    }
}
