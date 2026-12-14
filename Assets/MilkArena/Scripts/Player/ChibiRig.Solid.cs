using System.Collections.Generic;
using UnityEngine;

namespace MilkArena
{
    // Osito modular. Ninguna escala animada, ningún peso interpolado en la piel.
    // Las coordenadas son locales al Modelo, independientemente del mapa y equipo.
    public partial class ChibiRig
    {
        [Header("Presentación del osito")]
        public bool useSolidBear = true;
        Transform solid, trunk, facePivot, liner;
        MeshFilter cheeks;
        readonly Transform[] ears=new Transform[2], eyes=new Transform[2],
            legs=new Transform[2], soles=new Transform[2], sleeves=new Transform[2], paws=new Transform[2], mitts=new Transform[2];
        readonly List<MeshRenderer> fur=new List<MeshRenderer>();
        float gait, airborne, downBlend, headTilt, blinkClock;
        Vector3 travel=Vector3.forward;
        static readonly Vector3 FaceAt=new Vector3(0,.886f,0);
        static readonly Vector3 ChestAt=new Vector3(0,.414f,0);
        static readonly Color32 Ink=new Color32(46,22,23,255);

        Transform Pivot(Transform parent,string label,Vector3 at)
        {
            var t=new GameObject(label).transform;
            t.gameObject.layer=parent.gameObject.layer;
            t.SetParent(parent,false);
            t.localPosition=at;
            return t;
        }

        Transform Piece(Transform parent,string label,Mesh mesh,Vector3 at,Vector3 size,Color32? color=null)
        {
            Transform t=Pivot(parent,label,at);
            t.localScale=size;
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=t.gameObject.AddComponent<MeshRenderer>();
            if (color.HasValue) r.sharedMaterial=BearShapes.Paint(color.Value);
            else fur.Add(r);
            return t;
        }

        static void AttachTo(Transform anchor,Transform parent,Vector3 rest)
        {
            if (!anchor) return;
            anchor.SetParent(parent,false);
            anchor.localPosition=-rest;
            anchor.localRotation=Quaternion.identity;
            anchor.localScale=Vector3.one;
        }

        Combatant actor;
        AbilityController ability;
        float supportBlend, guardBlend, braceBlend, pulseTime, lastCooldown;
        HeroId lastPoseHero;
        bool wasDefending, wasBoosted;
        float castAge;
        const float CastTime=.61f;
        internal void Cue() { pulseTime=CastTime; }
        void OnEnable() { if (solid && actor) Combatant.AnyHealed+=OnCare; }
        void OnDisable() { Combatant.AnyHealed-=OnCare; }

        void OnCare(Combatant target, Combatant medic, float amount)
        {
            if (actor && medic==actor) Cue();
        }

        // También lee los estados que ya replica la red. No envía RPCs nuevos.
        float Gesture(float dt,float blend)
        {
            bool guarding=actor && actor.IsSpawned && actor.netFrontShield.Value;
            bool boosted=actor && actor.IsSpawned && actor.netBuff.Value!=0;
            float cooldown=ability ? ability.Cooldown01 : 0;
            if (Hero!=lastPoseHero || lying)
            {
                pulseTime=0;
                lastPoseHero=Hero;
                lastCooldown=0;
            }
            bool begin = cooldown>lastCooldown+.25f || (guarding && !wasDefending) || (boosted && !wasBoosted);
            wasDefending=guarding;
            wasBoosted=boosted;
            if (!lying && begin && Hero!=HeroId.Assault)
            {
                Cue();
                if (actor && Fx.I && Hero!=HeroId.Invisible)
                    Fx.I.CastAccent(Hero,transform.position,transform.forward,transform.right);
            }
            lastCooldown=cooldown;
            pulseTime=Mathf.Max(0,pulseTime-dt);
            castAge=1-pulseTime/CastTime;
            float pulse=Ease(castAge/.22f)*Ease((1-castAge)/.52f);
            supportBlend=Mathf.Lerp(supportBlend,ability && ability.HealArmed ? .64f:0f,blend);
            guardBlend=Mathf.Lerp(guardBlend,guarding?1f:0f,blend);
            braceBlend=Mathf.Lerp(braceBlend,mortarOut?1f:boosted ? .55f:0f,blend);
            return pulse;
        }

        void MakeSolidBear()
        {
            actor=GetComponent<Combatant>();
            ability=GetComponent<AbilityController>();
            restGunEuler=new Vector3(6,-74,0);
            idleGunPos=new Vector3(.025f,.506f,.32f);
            runGunPos=new Vector3(.024f,.526f,.33f);
            aimGunPos=new Vector3(.218f,.53f,.30f);
            bear.enabled=false;
            bearSkin.enabled=false;
            solid=Pivot(model,"Osito modular",Vector3.zero);
            trunk=Pivot(solid,"Pecho",ChestAt);
            facePivot=Pivot(trunk,"Cabeza",FaceAt-ChestAt);
            AttachTo(headAnchor,facePivot,FaceAt);
            AttachTo(chestAnchor,trunk,ChestAt);
            bearRoot.gameObject.SetActive(false);
            var ball=BearShapes.Round();
            Piece(trunk,"Panza",BearShapes.Round("panza",.87f,.118f),new Vector3(0,0,.009f),new Vector3(.279f,.295f,.239f));
            cheeks=Piece(facePivot,"Carita",BearShapes.Round("cara",.88f),Vector3.zero,new Vector3(.367f,.294f,.314f)).GetComponent<MeshFilter>();
            liner=Pivot(facePivot,"Borde del casco",new Vector3(0,.078f,0));
            var piping=new Color32(79,57,53,255);
            Piece(liner,"Forro",BearShapes.Round("forro",.38f),new Vector3(0,-.012f,0),new Vector3(.384f,.017f,.34f),piping);
            Piece(liner,"Visera",BearShapes.Rim(),Vector3.zero,Vector3.one,new Color32(164,142,122,255));
            for(int i=0;i<4;i++)
            {
                float a=Mathf.PI*(i+.5f)/2f;
                float peak=Mathf.Pow(Mathf.Max(0,Mathf.Cos(a)),5);
                Piece(liner,"Remache",ball,new Vector3(.397f*Mathf.Sin(a),-.003f+.012f*peak,
                    (.348f+.055f*peak)*Mathf.Cos(a)),Vector3.one*.009f,new Color32(255,222,170,255));
            }
            Piece(facePivot,"Sonrisa",BearShapes.Smile(),new Vector3(0,-.108f,.297f),Vector3.one,Ink);
            for (int i=0;i<2;i++)
            {
                float s=i==0?-1:1;
                string side=i==0?" I":" D";
                ears[i]=Piece(facePivot,"Oreja"+side,ball,new Vector3(s*.245f,.227f,-.026f),new Vector3(.097f,.109f,.073f));
                eyes[i]=Pivot(facePivot,"Mirada"+side,new Vector3(s*.113f,-.056f,.295f));
                eyes[i].localRotation=Quaternion.Euler(8,s*16,0);
                Piece(eyes[i],"Ojo",ball,Vector3.zero,new Vector3(.028f,.042f,.012f),Ink);
                Piece(eyes[i],"Brillo",ball,new Vector3(-.006f,.015f,.012f),Vector3.one*.0067f,new Color32(255,241,216,255));
                legs[i]=Piece(solid,"Pierna"+side,ball,Vector3.zero,new Vector3(.107f,.137f,.114f));
                soles[i]=Piece(solid,"Pie"+side,BearShapes.Sole(),Vector3.zero,Vector3.one);
                sleeves[i]=Piece(solid,"Brazo"+side,ball,Vector3.zero,new Vector3(.086f,.185f,.086f));
                paws[i]=Piece(solid,"Mano"+side,ball,Vector3.zero,new Vector3(.082f,.084f,.086f));
                mitts[i]=Piece(solid,"Manopla"+side,ball,Vector3.zero,Vector3.one);
            }
            // Coronas originales horneadas por Tools/FitBears.cs, en el espacio
            // de la cabeza. El ala continua oculta el borde de las correas.
            for (int i=0;i<helmets.Length;i++)
            {
                var hat=helmets[i];
                if (!hat) continue;
                var crown=Resources.Load<Mesh>("BearCrowns/"+((HeroId)i).ToString());
                var mf=hat.GetComponentInChildren<MeshFilter>(true);
                if (!crown || !mf) continue;
                mf.transform.SetParent(hat.transform,false);
                mf.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
                mf.transform.localScale=Vector3.one;
                var hero=(HeroId)i;
                if (hero==HeroId.Assault || hero==HeroId.Volt || hero==HeroId.Medic || hero==HeroId.Ghost || hero==HeroId.Shield || hero==HeroId.Armor)
                {
                    mf.gameObject.SetActive(false);
                    MakeCap(hat.transform,hero);
                }
                else mf.sharedMesh=BearShapes.Fit(crown,hero);
            }
            CacheEnvelope();
            SetFur(dropTeam);
            RefreshRenderers();
            ApplyHero(Hero);
            PoseSolid(0,0,false);
        }

        // Cúpula, baño de nata, orejas y remaches son superficies completas:
        // la visera común se monta una sola vez, sin el ala del escaneo.
        void MakeCap(Transform hat, HeroId id)
        {
            var shell=Pivot(hat,"Casquete",new Vector3(0,.96f,0));
            var cream=new Color32(255,239,204,255);
            var accent=new Color32(255,186,58,255);
            bool guard=id==HeroId.Shield || id==HeroId.Armor;
            var tint=id==HeroId.Shield ? new Color32(51,106,184,255) :
                id==HeroId.Armor ? new Color32(209,221,227,255) :
                id==HeroId.Ghost ? new Color32(56,65,76,255) :
                id==HeroId.Medic ? new Color32(253,242,221,255) :
                id==HeroId.Assault ? new Color32(28,157,158,255) : new Color32(240,180,45,255);
            Piece(shell,"Cúpula",BearShapes.Helmet(false),Vector3.zero,Vector3.one,tint);
            if (!guard && id!=HeroId.Medic && id!=HeroId.Ghost) Piece(shell,"Nata",BearShapes.Helmet(true),Vector3.zero,Vector3.one,cream);
            var ball=BearShapes.Round();
            for(int i=-1;i<=1;i+=2)
            {
                var ear=Piece(shell,"Oreja",ball,new Vector3(i*.227f,.274f,-.066f),new Vector3(.101f,.107f,.072f));
                ear.localRotation=Quaternion.Euler(0,i*13,-i*22);
                for(int k=0;k<3;k++)
                {
                    float a=i*(.85f+k*.87f);
                    Piece(shell,"Botón",ball,new Vector3(.376f*Mathf.Sin(a),.054f,.33f*Mathf.Cos(a)),
                        Vector3.one*.021f,new Color32(218,204,181,255));
                }
            }
            if(guard)
            {
                var plate=Pivot(shell,"Escudo de guardia",new Vector3(0,.128f,.308f));
                plate.localRotation=Quaternion.Euler(-20,0,0);
                var block=BearShapes.Round("esmaltado",.28f);
                var trim=id==HeroId.Shield ? accent : new Color32(56,81,96,255);
                var enamel=id==HeroId.Shield ? new Color32(30,69,137,255) : new Color32(54,151,168,255);
                Piece(plate,"Borde",block,Vector3.zero,new Vector3(.073f,.073f,.016f),trim).localRotation=Quaternion.Euler(0,0,45);
                Piece(plate,"Esmalte",block,new Vector3(0,0,.016f),new Vector3(.054f,.054f,.006f),enamel).localRotation=Quaternion.Euler(0,0,45);
                if (id==HeroId.Shield)
                    Piece(plate,"Estrella",block,new Vector3(0,0,.023f),new Vector3(.022f,.022f,.005f),cream).localRotation=Quaternion.Euler(0,0,45);
                else for(int k=-1;k<=1;k++)
                    Piece(plate,"Barra",block,new Vector3(k*.024f,0,.023f),new Vector3(.006f,.034f-Mathf.Abs(k)*.012f,.004f),cream);
            }
            if(id==HeroId.Ghost)
            {
                var crest=Pivot(shell,"Emblema de Sombra",new Vector3(0,.126f,.304f));
                crest.localRotation=Quaternion.Euler(-22,0,0);
                var bone=new Color32(255,232,182,255);
                var black=new Color32(44,37,45,255);
                var tile=BearShapes.Round("esmaltado",.28f);
                Piece(crest,"Medallón",ball,Vector3.zero,new Vector3(.101f,.103f,.025f),black);
                Piece(crest,"Calavera",ball,new Vector3(0,.012f,.019f),new Vector3(.078f,.066f,.02f),bone);
                for(int j=-1;j<=1;j+=2)
                {
                    Piece(crest,"Ojo",ball,new Vector3(j*.031f,.008f,.037f),new Vector3(.018f,.021f,.006f),black);
                    Piece(crest,"Diente",tile,new Vector3(j*.019f,-.054f,.025f),new Vector3(.014f,.019f,.009f),bone);
                }
            }
            if(id==HeroId.Medic)
            {
                var mark=Pivot(shell,"Salud",new Vector3(0,.129f,.308f));
                mark.localRotation=Quaternion.Euler(-23,0,0);
                var red=new Color32(220,56,61,255);
                var block=BearShapes.Round("esmaltado",.28f);
                Piece(mark,"Vertical",block,Vector3.zero,new Vector3(.031f,.082f,.014f),red);
                Piece(mark,"Horizontal",block,Vector3.zero,new Vector3(.082f,.031f,.013f),red);
            }
            if(id==HeroId.Volt)
            {
                var plate=Pivot(shell,"Insignia",new Vector3(0,.092f,.323f));
                plate.localRotation=Quaternion.Euler(-16,0,0);
                Piece(plate,"Base",ball,Vector3.zero,new Vector3(.065f,.065f,.015f),new Color32(92,59,41,255));
                var bar=BearShapes.Round("esmaltado",.28f);
                for(int i=-1;i<=1;i+=2)
                    Piece(plate,"Rayo",bar,new Vector3(-i*.009f,i*.02f,.016f),new Vector3(.011f,.029f,.005f),accent).localRotation=Quaternion.Euler(0,0,-32f);
                Piece(plate,"Puente",bar,new Vector3(0,0,.016f),new Vector3(.026f,.009f,.005f),accent);
            }
        }

        Transform capePivot;
        internal bool Tailor(Transform part,WearSlot slot,int item)
        {
            if(!solid) return false;
            var gold=new Color32(251,188,83,255);
            var satin=new Color32(190,35,60,255);
            var ball=BearShapes.Round();
            if(slot==WearSlot.Back && item==2)
            {
                var collar=Pivot(part,"Capa ajustada",new Vector3(0,.59f,-.214f));
                capePivot=Pivot(collar,"Vuelo",Vector3.zero);
                Piece(capePivot,"Paño",BearShapes.Cape(false),Vector3.zero,Vector3.one,satin);
                Piece(capePivot,"Ribete",BearShapes.Cape(true),Vector3.zero,Vector3.one,gold);
                Piece(collar,"Cuello",ball,new Vector3(0,0,.052f),new Vector3(.18f,.037f,.09f),new Color32(140,24,45,255));
                Piece(collar,"Broche",ball,new Vector3(0,0,-.034f),new Vector3(.039f,.039f,.014f),gold);
                Piece(collar,"Esmalte",ball,new Vector3(0,0,-.045f),new Vector3(.024f,.024f,.011f),new Color32(28,164,160,255));
                return true;
            }
            if(slot==WearSlot.Hat && item==7)
            {
                var band=Pivot(part,"Diadema",new Vector3(0,.997f,0));
                Piece(band,"Banda",BearShapes.Round("banda",.26f),Vector3.zero,new Vector3(.369f,.036f,.319f),new Color32(113,65,47,255));
                Piece(band,"Placa",ball,new Vector3(0,0,.317f),new Vector3(.057f,.048f,.013f),gold);
                for(int i=-1;i<=1;i+=2)
                    Piece(band,"Hebilla",ball,new Vector3(i*.328f,0,.136f),new Vector3(.023f,.023f,.023f),gold);
            }
            return false;
        }

        void SetFur(Team team)
        {
            var mat=BearShapes.Paint(team==Team.Milk ? new Color32(255,226,187,255) : new Color32(159,88,56,255));
            foreach (var part in fur) part.sharedMaterial=mat;
        }

        void DressHead(bool hasHelmet)
        {
            cheeks.sharedMesh=BearShapes.Round(hasHelmet?"cara":"cabeza",.88f);
            liner.gameObject.SetActive(hasHelmet);
            foreach(var ear in ears) ear.gameObject.SetActive(!hasHelmet && !HeadCovered);
        }

        // Apoyo exacto en la rodada: proyecta sólo las piezas exteriores al eje
        // vertical. Los vértices de cada malla compartida se leen una sola vez.
        static readonly Dictionary<Mesh,Vector3[]> points=new Dictionary<Mesh,Vector3[]>();
        readonly List<MeshFilter> envelope=new List<MeshFilter>();

        void CacheEnvelope()
        {
            foreach (var part in solid.GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh mesh=part.sharedMesh;
                if (!mesh || !mesh.isReadable) continue;
                if (!points.ContainsKey(mesh)) points[mesh]=mesh.vertices;
                envelope.Add(part);
            }
            var bare=BearShapes.Round("cabeza",.88f);
            if (!points.ContainsKey(bare)) points[bare]=bare.vertices;
        }

        float FloorOffset(Quaternion rotation)
        {
            var matrix=Matrix4x4.Rotate(rotation)*solid.worldToLocalMatrix;
            float bottom=float.PositiveInfinity;
            foreach (var part in envelope)
            {
                if (!part || !part.gameObject.activeInHierarchy ||
                    !points.TryGetValue(part.sharedMesh,out var cloud)) continue;
                var row=(matrix*part.transform.localToWorldMatrix).GetRow(1);
                float min=float.PositiveInfinity;
                for (int k=0;k<cloud.Length;k++)
                {
                    var p=cloud[k];
                    float h=p.x*row.x+p.y*row.y+p.z*row.z;
                    if (h<min) min=h;
                }
                bottom=Mathf.Min(bottom,min+row.w);
            }
            return float.IsInfinity(bottom)?0:-bottom;
        }

        static float Ease(float x)=>Mathf.SmoothStep(0f,1f,Mathf.Clamp01(x));

        // Los brazos son dos sólidos que se solapan. La distancia se limita,
        // nunca se estira el torso para acomodar una pose extrema.
        static void Bridge(Transform part, Vector3 a, Vector3 b)
        {
            var axis=b-a;
            part.localPosition=(a+b)*.5f;
            if(axis.sqrMagnitude>.000001f) part.localRotation=Quaternion.FromToRotation(Vector3.up,axis.normalized);
        }

        void PoseSolid(float dt,float speed,bool rolling)
        {
            float smooth=1f-Mathf.Exp(-15f*dt);
            float pulse=Gesture(dt,smooth);
            if(capePivot)
            {
                float ripple=1.8f*Mathf.Sin(Time.time*3.4f)+gait*4f*Mathf.Sin(phase*2f);
                capePivot.localRotation=Quaternion.Euler(3f+gait*21f+airborne*25f+ripple,4f*gait*Mathf.Sin(phase),0);
                capePivot.gameObject.SetActive(!lying && !rolling);
            }
            float progress=rolling?Mathf.Clamp01(roll01):0;
            float tuck=Ease(progress/.165f)*Ease((1-progress)/.19f);
            float cycle=Mathf.Clamp01((progress-.065f)/.83f);
            float turn=Mathf.Lerp(cycle,Ease(cycle),.45f);
            float fall=Ease(downBlend);
            float active=(1-tuck)*(1-fall);
            gait=Mathf.Lerp(gait,grounded && !rolling && !lying ? speed : 0f,smooth);
            airborne=Mathf.Lerp(airborne,!grounded && !rolling && !lying?1f:0f,smooth);
            if (smoothLocalVel.sqrMagnitude>.16f)
                travel=Vector3.Lerp(travel,smoothLocalVel.normalized,smooth);
            float c=Mathf.Cos(phase), s=Mathf.Sin(phase);
            float joy=moodSign>0 ? mood01*active:0, sad=moodSign<0 ? mood01*active:0;
            float guard=guardBlend*active, brace=braceBlend*active;
            float cast=pulse*active;
            float care=Mathf.Max(supportBlend,Hero==HeroId.Medic?pulse:0)*active;
            float scan=(Hero==HeroId.Recon?cast:0);
            float spin=Hero==HeroId.Ghost?cast:0;
            float launch=Hero==HeroId.Air?cast:0;
            float plant=Hero==HeroId.Trap?cast:0;
            float surge=Hero==HeroId.Volt?cast:0;
            float shell=Hero==HeroId.Armor?cast:0;
            float cloak=Hero==HeroId.Invisible?cast:0;
            float wind=cast*(1-2*Ease((castAge-.18f)/.34f));
            float toss=throwT>=0 ? Mathf.Sin(Mathf.PI*throwT)*active:0f;
            float breath=Mathf.Sin(Time.time*2.6f)*.006f*(1-gait);
            float bounce=.021f*gait*(-Mathf.Cos(2*phase));
            float pump=pumping ? .036f*Mathf.Sin(pumpPhase):0;
            float hop=joy*.1f*Mathf.Abs(Mathf.Sin(Time.time*7.5f));
            float bob=(breath+bounce+pump+Mathf.Clamp(squash*.087f,-.023f,.017f)-sad*.024f)*active;
            bob-=.036f*guard+.024f*brace+.023f*cast+.04f*plant+.033f*spin+.021f*shell;
            bob+=launch*.024f-surge*.021f*wind;
            float tilt=Mathf.Clamp(smoothLocalVel.x*1.05f,-7,7)*active;
            headTilt=Mathf.Lerp(headTilt,Mathf.Clamp(aimPitch,-48f,48f)*.31f,smooth);
            trunk.localPosition=ChestAt+new Vector3(.016f*s*gait*active,bob+.042f*tuck,-.034f*tuck);
            trunk.localRotation=Quaternion.Euler(7*gait*active+22*tuck-bodyKick*5+guard*7+brace*5+cast*4,4*s*gait*active,-tilt*.7f+2*s*gait*active);
            trunk.localRotation*=Quaternion.Euler(12*plant-13*launch-5*surge+7*cloak,
                wind*(spin*24+surge*13+shell*10)-13*toss+8*care,6*scan-4*guard+6*toss);
            facePivot.localPosition=FaceAt-ChestAt+new Vector3(0,-.192f*tuck,.05f*tuck-.012f*gait*active);
            facePivot.localRotation=Quaternion.Euler((headTilt-6*gait+13*sad-7*joy-guard*6+care*7-cast*6)*active+16*tuck,-3*s*gait*active+scan*(24-40*castAge),tilt*.4f-s*gait*active+care*7+4*shell);
            blinkClock=Mathf.Repeat(blinkClock+dt,3.65f);
            float blink=1-Ease(Mathf.Abs(blinkClock-3.48f)/.076f);
            // La animación original de la cadera invisible no debe arrastrar el equipo.
            hips.SetLocalPositionAndRotation(new Vector3(0,bob+hop,0),Quaternion.identity);
            if (!rolling)
            {
                var p=gunSocket.localPosition;
                Vector3 shift=new Vector3(-.061f,.019f,.079f);
                float lift=reload01>=0 ? Ease(Mathf.Min(reload01,1f-reload01)*6):0;
                shift=Vector3.Lerp(shift,new Vector3(.038f,.012f,.025f),lift)*(1-mood01);
                shift+=new Vector3(.061f*care+.08f*scan+.06f*plant,-.048f*guard-.035f*care-.04f*plant,.019f*guard);
                shift+=new Vector3(-.12f*toss-.05f*surge,-.046f*toss-.035f*shell,.007f*toss);
                gunSocket.localRotation*=Quaternion.Euler(wind*5f,0,cast*4f);
                gunSocket.localPosition=p+shift;
                handL.localPosition+=shift;
                handR.localPosition+=shift;
            }

            for(int i=0;i<2;i++)
            {
                float sign=i==0?-1:1;
                eyes[i].localScale=new Vector3(1,Mathf.Lerp(1,.09f,Mathf.Max(blink,fall)),1);
                float swing=Mathf.Max(0,c*sign);
                Vector3 step=travel*(sign*s*.135f*gait*active);
                step.x*=.46f;
                step.y=.091f*swing*swing*gait*active;
                step+=new Vector3(0,.082f+sign*.041f,sign*.076f)*airborne*active;
                var foot=new Vector3(sign*(.135f+.039f*guard+.022f*brace),0,0)+step;
                foot=Vector3.Lerp(foot,new Vector3(sign*.139f,.266f,.113f),tuck);
                soles[i].localPosition=foot;
                soles[i].localRotation=Quaternion.Euler(-9*airborne*active-34*tuck,7*sign,0);
                Bridge(legs[i],new Vector3(sign*.133f,.242f+.141f*tuck+bob*.6f,-.015f),foot+Vector3.up*.108f);
                var shoulder=trunk.localPosition+trunk.localRotation*new Vector3(sign*.244f,.082f,.014f);
                
                // Posar las manoplas POR DEBAJO del accesorio, en su marco local.
                bool primary=weaponIndex==0;
                float front=ShotgunOut ? .223f+PumpOffset()*gunScale : .195f;
                float z=i==0 ? (primary?front:.055f) : (primary?-.122f:-.052f);
                // Apoyar la palma por la cara interior para dejar libre la silueta.
                float inset = primary && primaryModel==WeaponId.M4 ? -.077f : -.057f;
                var hold=new Vector3(i==0?inset:-.067f,i==0?-.113f:-.121f,z);
                var target=gunSocket.localPosition+gunSocket.localRotation*hold+Vector3.up*bob;
                if (reload01>=0 && i==0)
                {
                    float reach=Ease((reload01-.12f)/.22f)*Ease((.86f-reload01)/.19f);
                    target=Vector3.Lerp(target,new Vector3(-.035f,.318f,.276f),reach);
                }
                if (rolling) target=new Vector3(sign*.24f,.402f,.222f);
                if (i==0)
                {
                    target=Vector3.Lerp(target,new Vector3(-.307f,.644f,.242f),care);
                    target=Vector3.Lerp(target,new Vector3(-.279f,.563f,.214f),guard);
                    target=Vector3.Lerp(target,new Vector3(-.365f,.738f,.163f),scan);
                    target=Vector3.Lerp(target,new Vector3(-.302f,.2f,.242f),plant);
                    target=Vector3.Lerp(target,new Vector3(-.36f,.58f,.254f),surge);
                    target=Vector3.Lerp(target,new Vector3(-.321f,.36f,.117f),launch);
                    target=Vector3.Lerp(target,new Vector3(-.044f,.54f,.293f),shell);
                    target=Vector3.Lerp(target,new Vector3(-.334f,.66f,.218f),cloak);
                    target=Vector3.Lerp(target,new Vector3(-.413f,.482f,.06f),spin);
                }
                if (pushingCart && i==0) target=new Vector3(-.247f,.45f,.31f);
                if (throwT>=0 && i==1)
                {
                    float t=Ease(throwT/.17f)*Ease((1-throwT)/.4f);
                    var arc=Vector3.Lerp(new Vector3(.386f,.746f,.065f),new Vector3(.262f,.544f,.425f),Ease((throwT-.17f)/.43f));
                    target=Vector3.Lerp(target,arc,t);
                }
                target=Vector3.Lerp(target,new Vector3(sign*.38f,.68f+.052f*Mathf.Sin(Time.time*11f),.135f),joy);
                target=Vector3.Lerp(target,new Vector3(sign*.238f,.376f,.133f),tuck);
                target=Vector3.Lerp(target,new Vector3(sign*.326f,.305f,.092f),fall);
                var palm=shoulder+Vector3.ClampMagnitude(target-shoulder,.425f);
                paws[i].localPosition=palm;
                // Una vuelta redondeada de los dedos, que se recoge al soltar.
                float closed=rolling||lying||pushingCart||reload01>=0 ? 0f : active*(1-mood01);
                if (i==0) closed*=1-Mathf.Max(cast,Mathf.Max(care,guard));
                else closed*=1-toss;
                var finger=palm+gunSocket.localRotation*new Vector3(i==0?.091f:.086f,.006f,0);
                mitts[i].localPosition=Vector3.Lerp(palm,finger,closed);
                mitts[i].localRotation=gunSocket.localRotation;
                mitts[i].localScale=new Vector3(.048f,.063f,.064f);
                var elbow=shoulder+new Vector3(sign*.046f,-.031f,.019f);
                float len=(elbow-palm).magnitude;
                sleeves[i].localScale=new Vector3(.088f,.5f*len+.05f,.088f);
                Bridge(sleeves[i],elbow,palm);
            }

            // Una vuelta sincronizada con roll01, también en clientes remotos.
            // El pivote se acerca a la masa recogida y deja los pies en su sitio al salir.
            var axis=travel.sqrMagnitude>.1f ? Vector3.Cross(Vector3.up,travel.normalized) : Vector3.right;
            var rotation=Quaternion.AngleAxis(360*turn,axis)*Quaternion.Euler(-90*fall,0,0);
            Vector3 center=new Vector3(0,.59f,.043f);
            var offset=center-rotation*center+Vector3.up*hop;
            if (fall>0) offset=new Vector3(0,.375f*fall,.12f*fall);
            if (rolling || fall>0) offset.y=FloorOffset(rotation);
            solid.SetLocalPositionAndRotation(offset,rotation);
        }
    }
}
