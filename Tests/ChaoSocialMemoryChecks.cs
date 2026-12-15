using System;
using System.IO;
using System.Linq;
using Mori;

// U.7 deterministic checks: one partner choice for every mode (eligibility separate from scoring),
// semantic relationship events counted once, identical records for every role, the one memory clock,
// fear as decaying memory data, the trait growth limit and an unchanged save format.
internal static class ChaoSocialMemoryChecks
{
    private static PetState Chao(string name,int sociability=0)=>new(){Name=name,Energy=60,Fullness=80,Fun=70,Joy=50,SocialNeed=40,Sociability=sociability};
    private static PetState Root(params string[] peers)
    {
        var root=Chao("Mori");root.GardenEggs.Clear();
        foreach(var id in peers)root.GardenEggs.Add(new(){Id=id,Hatched=true,Chao=Chao(id)});
        return root;
    }
    private static void Know(PetState root,string a,string b,int ab,int ba)
    {var link=root.SocialLink(a,b,true)!;link.Met=link.Introduced=true;link.SetScoreFrom(a,ab);link.SetScoreFrom(b,ba);}
    private static string Signature(ChaoMemoryEvent e)=>$"{e.Kind}|{e.Source}|{e.Area}|{e.Valence:0.###}|{e.Importance:0.###}|{e.Occurrences}|{e.Place}";
    private static string Records(PetState p)=>string.Join(";",p.History.Events.Select(Signature));

    internal static void Run(Action<bool,string> check)
    {
        // ---- Partner choice: garden and expedition give the same partner for the same inputs ----
        string[] Draws(SocialContextRules rules)
        {
            var root=Root("b","c","d");Know(root,"main","b",40,30);Know(root,"main","c",5,5);Know(root,"main","d",70,60);
            var seeker=Chao("Seeker");
            var facts=new[]{new SocialCandidateFacts("b",2),new SocialCandidateFacts("c",4),new SocialCandidateFacts("d",6)};
            return Enumerable.Range(0,60).Select(_=>ChaoSocial.ChoosePartner(root,"main",seeker,facts,rules,"Test") ?? "-").ToArray();
        }
        var gardenDraws=Draws(SocialContextRules.Garden);var tripDraws=Draws(SocialContextRules.Expedition);
        check(gardenDraws.SequenceEqual(tripDraws) && gardenDraws.Distinct().Count()>1,
            "partner choice: the garden and an expedition choose the same partners for identical inputs (one scorer, one per-Chao RNG)");

        // ---- Eligibility is a separate filter; scoring does not change with it ----
        {
            var root=Root("b","c","e");Know(root,"main","b",20,20);Know(root,"main","c",20,-5);
            var seeker=Chao("Seeker");
            var facts=new[]{new SocialCandidateFacts("b",3),new SocialCandidateFacts("c",3),new SocialCandidateFacts("e",3),
                new SocialCandidateFacts("f",12),new SocialCandidateFacts("g",2,Visible:false),new SocialCandidateFacts("h",2,Free:false)};
            var rows=ChaoSocial.Eligible(root,"main",facts,SocialContextRules.Expedition).ToDictionary(r=>r.Id,r=>r.Reason);
            check(rows["b"]=="Eligible" && rows["c"]=="Negative relationship" && rows["e"]=="Not acquainted" && rows["f"]=="Out of range" &&
                rows["g"]=="Not visible" && rows["h"]=="Busy or already paired","eligibility gives one reason per excluded candidate (distance, sight, busy, acquaintance, negative direction)");
            var before=ChaoSocialPartnerScorer.Evaluate(root,"main",seeker,"c",3);
            string? chosen=ChaoSocial.ChoosePartner(root,"main",seeker,facts,SocialContextRules.Expedition,"Test");
            var after=ChaoSocialPartnerScorer.Evaluate(root,"main",seeker,"c",3);
            check(chosen=="b" && seeker.SocialSelection.LastCandidates.Select(c=>c.Id).SequenceEqual(new[]{"b"}) &&
                seeker.SocialSelection.LastEligibility.Count==6 && before==after,
                "ineligible candidates never reach the scorer, and the score of a candidate does not depend on the filter");
            check(ChaoSocial.ChoosePartner(root,"main",seeker,facts.Where(f=>f.Id!="b"),SocialContextRules.Expedition,"Test")==null,
                "no eligible candidate: no partner (no fallback to an excluded one)");
        }

        // ---- Each relationship event counts once; distinct legal events all count ----
        {
            var root=Root("b");var a=root;var b=root.GardenEggs[0].Chao!;
            int before=root.SocialLink("main","b",true)!.Score;
            bool first=ChaoSocial.Introduce(root,"main",a,"b",b,"introduction-1");
            bool again=ChaoSocial.Introduce(root,"main",a,"b",b,"introduction-1");
            var link=root.SocialLink("main","b")!;
            check(first && !again && link.Met && link.Introduced && link.Score==before+4 && a.History.Events.Count(e=>e.Kind==ChaoMemoryKind.Introduction)==1 &&
                b.History.Events.Count(e=>e.Kind==ChaoMemoryKind.Introduction)==1,"introduction: one acquaintance, the U.2 value (+4), one memory on each side");
            link.SetScoreFrom("main",-10);link.SetScoreFrom("b",-6);
            ChaoSocial.Reconciled(root,"main","b","reconcile-1");ChaoSocial.Reconciled(root,"main","b","reconcile-1");
            check(link.ScoreFrom("main")==-9 && link.ScoreFrom("b")==-5,"a repeated reconciliation callback counts once (+1 per negative direction)");
            ChaoSocial.Reconciled(root,"main","b","reconcile-2");
            check(link.ScoreFrom("main")==-8 && link.ScoreFrom("b")==-4,"a second, distinct reconciliation counts again");
            int duplicates=root.SocialDuplicates;
            ChaoSocial.SpentTimeTogether(root,ChaoSocialActivity.Ball,new[]{("main",a),("b",b)},"shared-ball","garden","ball-7","ball-7");
            ChaoSocial.SpentTimeTogether(root,ChaoSocialActivity.Ball,new[]{("main",a),("b",b)},"shared-ball","garden","ball-7","ball-7");
            check(a.History.Events.Count(e=>e.Source=="shared-ball")==1 && b.History.Events.Single(e=>e.Source=="shared-ball").Occurrences==1 &&
                root.SocialDuplicates==duplicates+1,"a repeated completion callback of a ball game is ignored and counted as a duplicate");
            ChaoSocial.BecamePartners(root,"main","b","courtship-1",a,b);
            check(link.Partner && link.Score==55,"courtship keeps its values (Partner, score at least 55)");
            var walkRoot=Root("b");var wa=walkRoot;var wb=walkRoot.GardenEggs[0].Chao!;
            ChaoSocial.SpentTimeTogether(walkRoot,ChaoSocialActivity.CompanionWalk,new[]{("main",wa),("b",wb)},"walk-garden","garden","walk-1");
            var br=Root("b");ChaoSocial.SpentTimeTogether(br,ChaoSocialActivity.RestBreak,new[]{("main",br),("b",br.GardenEggs[0].Chao!)},"rest-garden","garden","rest-b");
            check(br.History.Events.Count==0 && br.GardenEggs[0].Chao!.History.Events.Count==0 && br.SocialSelection.LastCompletedPartner=="b","the garden rest break keeps its U.4 rule: no memory or relationship, only partner recency");
            check(wa.History.Events.Count==0 && wa.SocialSelection.LastCompletedPartner=="b" && wb.SocialSelection.LastCompletedPartner=="main",
                "a finished walk changes only partner recency (no memory or relationship value, as before)");
        }

        // ---- Identical records for Mori, a resident and a companion ----
        {
            // Roles are only who drives the body; the same event leaves the same record on each.
            var mori=Chao("Mori");var resident=Chao("Resident");var companion=Chao("Companion");
            foreach(var p in new[]{mori,resident,companion}){p.History.Seconds=500;p.History.LastArea="garden";}
            var site=new ChaoExperienceSite("garden",new WorldPoint(1.6f,0,-9.4f),"perch-rocks");
            foreach(var p in new[]{mori,resident,companion}){new ChaoImpact().Landing(p,true,site);new ChaoImpact().Thrown(p,true);ChaoExperience.Excursion(p,"pillar2",true,site);}
            check(Records(mori)==Records(resident) && Records(resident)==Records(companion) && mori.History.Events.Count==3,
                "a hard landing, a throw and an excursion leave identical records on Mori, a resident and a companion");
            check(mori.History.Events.Any(e=>e.Kind==ChaoMemoryKind.Unpleasant && e.Source=="perch-rocks" && e.Place!=null) &&
                mori.History.Events.Count(e=>e.Participants.Contains(PetState.CurrentHero))==1,
                "physical experience is bound to its object (perch) and place; a throw is remembered once, with the player");
            check(!new ChaoImpact().Landing(Chao("x"),false,site) && new ChaoImpact().Landing(Chao("y"),true,null),"an ordinary landing leaves nothing; without a site the U.6 reaction is unchanged");

            var root=Root("r","c");var r=root.GardenEggs[0].Chao!;var c=root.GardenEggs[1].Chao!;Know(root,"main","r",10,10);Know(root,"r","c",10,10);
            ChaoSocial.SpentTimeTogether(root,ChaoSocialActivity.SharedRest,new[]{("main",root),("r",r)},"rest-meadow","meadow","rest-1");
            ChaoSocial.SpentTimeTogether(root,ChaoSocialActivity.SharedRest,new[]{("r",r),("c",c)},"rest-meadow","meadow","rest-2");
            string Rest(PetState p,string peer)=>Signature(p.History.Events.Single(e=>e.Kind==ChaoMemoryKind.SharedRest && e.Participants.Contains(peer)));
            check(Rest(root,"r")==Rest(r,"main") && Rest(r,"c")==Rest(c,"r") && Rest(root,"r")==Rest(c,"r"),
                "a shared rest is written once to each participant, identically for every pairing of roles");
            var journalA=root.SocialSelection.Journal.Last();var journalB=r.SocialSelection.Journal.First();
            ChaoSocial.Interrupted(new[]{("main",root),("r",r)},ChaoSocialActivity.CompanionWalk,"Interrupted","Picked up by the player");
            var ia=root.SocialSelection.Journal.Last();var ib=r.SocialSelection.Journal.Last();
            check(ia.Kind=="Interrupted" && ib.Kind=="Interrupted" && ia.Detail==ib.Detail && !ia.Counted && root.History.Events.Count(e=>e.Kind==ChaoMemoryKind.SharedRest)==1,
                "an interrupted shared action is reflected identically for both participants and writes no memory");
        }

        // ---- One memory clock: pause, transitions, rebind ----
        {
            var garden=new ChaoSimulationContext("garden",ChaoRestContext.Garden);
            var trip=new ChaoSimulationContext("expedition/meadow",ChaoRestContext.Expedition);
            var p=Chao("Clock");p.History.Seconds=100;
            garden.BeginStep();p.Physiology.Step(garden,2);
            check(Math.Abs(p.History.Seconds-102)<1e-6,"the memory clock advances only through the one physiological step");
            double paused=p.History.Seconds;
            check(!p.Physiology.Step(garden,2) && p.History.Seconds==paused,"a pause (no context step) and a repeated step do not advance it");
            p.Physiology.Enter(trip,()=>true);garden.BeginStep();trip.BeginStep();
            p.History.Visit(WorldCatalog.Meadow,"Windfall Meadow");
            check(!p.Physiology.Step(garden,1) && p.Physiology.Step(trip,1) && Math.Abs(p.History.Seconds-103)<1e-6,
                "a zone transition neither resets the clock nor lets two contexts advance it");
            var edited=SaveStore.Snapshot(p);edited.KeepCurrentRuntimeFrom(p);trip.BeginStep();
            bool oldStep=p.Physiology.Step(trip,1),newStep=edited.Physiology.Step(trip,1);
            check(!oldStep && newStep && Math.Abs(edited.History.Seconds-104)<1e-6 && Math.Abs(p.History.Seconds-103)<1e-6,
                "an editor rebind does not double the clock: only the successor advances");
        }

        // ---- Fear: memory data bound to a place/object, decaying by the common rule ----
        {
            var p=Chao("Fear");p.History.Seconds=1000;p.History.LastArea="garden";
            var site=new ChaoExperienceSite("garden",new WorldPoint(4,2,4),"perch-pillar1");
            ChaoExperience.HardLanding(p,site);
            float fresh=p.History.ObjectBias("perch-pillar1","garden"),place=p.History.PlaceBias("garden",new WorldPoint(4,0,4.5f));
            p.History.Seconds+=20000;float later=p.History.ObjectBias("perch-pillar1","garden");
            p.History.Seconds+=400000;float faded=p.History.ObjectBias("perch-pillar1","garden");
            check(fresh<0 && place<0 && later<0 && later>fresh && faded>later && faded>-.002f,
                "a hard landing at a perch is a negative ObjectBias/PlaceBias that decays by the common Influence rule");
            check(p.History.ObjectBias("perch-pillar2","garden")==0,"fear is bound to the object it happened at");
            var option=new ChaoOption("Pillar","pillar1",ChaoFeasibility.Routine,"Free reachable perch",1,Effort:1);
            var calm=ChaoDecisionEngine.Evaluate(option,new(.5f,0,0));
            var afraid=ChaoDecisionEngine.Evaluate(option,new(.5f,0,0,Experience:.5f*fresh));
            check(afraid.FinalScore<calm.FinalScore && ChaoDecisionEngine.Evaluate(option,new(.5f,0,0,Experience:0)).FinalScore==calm.FinalScore,
                "the remembered fall lowers that perch's weight through the U.3 Experience factor; no memory leaves it unchanged");
            int curiosity=p.Curiosity,kindness=p.Kindness;var personality=p.Personality;
            for(int i=0;i<40;i++){ChaoExperience.HardLanding(p,site with{Source="perch-"+i});p.History.Seconds+=200;}
            check(p.Curiosity==curiosity && p.Kindness==kindness && ReferenceEquals(p.Personality,personality),"falls do not change innate personality");
        }

        // ---- Trait growth limit through social events ----
        {
            var root=Root(Enumerable.Range(0,40).Select(i=>"peer"+i).ToArray());root.Sociability=0;root.Kindness=5;
            int kindness=root.Kindness;
            for(int i=0;i<40;i++)
            {
                var peer=root.GardenEggs[i];Know(root,"main",peer.Id,10,10);
                ChaoSocial.SpentTimeTogether(root,ChaoSocialActivity.SharedRest,new[]{("main",root),(peer.Id,peer.Chao!)},"rest-garden","garden","rest-"+i);
                ChaoSocial.Helped(root,"main",root,peer.Id,peer.Chao!,"item-"+i,"garden","help-"+i);
                root.History.Seconds+=200;
            }
            check(root.Sociability<=8 && root.Sociability>0 && root.Kindness==kindness,"social growth stays within +8 per trait; Kindness and Curiosity stay innate");
        }

        // ---- Save format: unchanged, old saves load without loss ----
        {
            string dir=Path.Combine(Path.GetTempPath(),"mori-u7-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
            try
            {
                var root=Root("b");var b=root.GardenEggs[0].Chao!;Know(root,"main","b",12,8);root.History.LastArea="garden";
                ChaoSocial.SpentTimeTogether(root,ChaoSocialActivity.SharedRest,new[]{("main",root),("b",b)},"rest-garden","garden","rest-x");
                ChaoExperience.HardLanding(root,new("garden",new WorldPoint(1,0,1),"perch-rocks"));
                string file=Path.Combine(dir,"pet.json");SaveStore.Save(file,root);
                string json=File.ReadAllText(file);
                var loaded=SaveStore.Load(file,out var note);SaveStore.Save(file,loaded);var again=SaveStore.Load(file,out var note2);
                check(note=="" && note2=="" && !json.Contains("SocialLedger") && !json.Contains("Journal") &&
                    Records(again)==Records(root) && Records(again.GardenEggs[0].Chao!)==Records(b) &&
                    again.SocialLink("main","b")!.ScoreFrom("main")==root.SocialLink("main","b")!.ScoreFrom("main"),
                    "load → save → load keeps memories and relationships; U.7 runtime state is never saved (format unchanged)");
                var old=SaveStore.Snapshot(new PetState());old.History.Events.Clear();
                string legacy=Path.Combine(dir,"old.json");SaveStore.Save(legacy,old);var legacyLoaded=SaveStore.Load(legacy,out var legacyNote);
                check(legacyNote=="" && legacyLoaded.History.Events.Count==0 && legacyLoaded.SocialDuplicates==0,"a save without U.7 data loads as before");
            }
            finally{if(Directory.Exists(dir))Directory.Delete(dir,true);}
        }
    }
}
