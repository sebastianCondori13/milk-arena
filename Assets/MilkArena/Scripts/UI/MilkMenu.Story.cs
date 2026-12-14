using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static MilkArena.MilkUi;

namespace MilkArena
{
    /// <summary>
    /// Historia de Milk Arena en viñetas: sale sola la primera vez y se puede volver a ver desde el inicio.
    /// La guerra de Lactalia · cuento animado (narrador: Camilo, ElevenLabs) con dibujos del propio juego.
    /// </summary>
    public partial class MilkMenu
    {
        const string StoryKey = "milk.story";
        const string VoiceKey = "milk.story.voice";
        static readonly string[] StoryTitles = {
            "Las islas de Lactalia",
            "Dos mejores amigos",
            "El código secreto",
            "La lechera perdida",
            "La manopla blanca",
            "La primera batalla",
            "Doce héroes",
            "Un caracol cartero",
            "La promesa olvidada",
            "La verdad",
            "Cuatro golpes",
            "Juntos",
            "La Copa de las Islas",
            "Tu turno"
        };
        static readonly string[] StoryText = {
            "Hace mucho tiempo, en el cielo de Lactalia, flotaban islas llenas de vida: unas de Leche y otras de Chocolate. Y todas se mantenían en el aire gracias a una sola cosa: las lecheras mágicas.",
            "Nata era una osita de Leche que cuidaba la Granja. Trufa, un osito de Chocolate que trabajaba en la fábrica. Un puente de tuberías unía sus islas, y por ahí se hablaban cada noche.",
            "Golpeaban la tubería con una cuchara. Dos golpes querían decir: estoy bien. Tres: vuelve a casa. Y cuatro, el más importante de todos: aguanta, voy por ti.",
            "Una noche, Nata se quedó dormida haciendo guardia. Al despertar, la última lechera de la Granja había desaparecido. En el piso solo quedaba una huella de chocolate.",
            "Esa misma noche, la fábrica de chocolate se quedó sin presión. Junto a la válvula, Trufa encontró una manopla blanca. Era la que él mismo le había regalado a Nata.",
            "Cada uno creyó que el otro era el ladrón. Se encontraron a mitad del puente, se pusieron los cascos y nadie quiso escuchar. Así empezó la guerra entre la Leche y el Chocolate.",
            "Los dos bandos llamaron a sus mejores héroes: el de Asalto, el Médico, el Artillero, la Sombra y muchos más. Cada uno con su propio casco y un poder especial.",
            "En plena pelea apareció un caracol cartero, lento y muy tranquilo. En su caparazón llevaba la lechera perdida, con una nota: entrega urgente para la escuela de la Isla Baja.",
            "La nota tenía dos firmas: la de Nata y la de Trufa. De pequeños habían prometido que, si una isla empezaba a caer, los caracoles podían llevarse la leche para salvarla.",
            "La huella era del caracol, que se había manchado en la fábrica. La manopla tapaba una fuga. Nadie había robado nada. Y mientras ellos peleaban, la escuela seguía cayendo.",
            "Entonces, por la tubería, sonaron dos golpecitos muy débiles: eran los niños de la escuela. Nata y Trufa se miraron, y juntos respondieron con cuatro golpes: aguanten, vamos por ustedes.",
            "La Leche cargó las lecheras y el Chocolate protegió a los caracoles. Trabajaron toda la noche, hasta que la escuela volvió a subir entre las nubes. Nadie se quedó atrás.",
            "Desde ese día ya no pelean en serio. Compiten en la Copa de las Islas: dos equipos, una lechera de cada color, y gana quien lleve más a su base. Eso sí, nadie quiere perder.",
            "Esta noche la tubería volvió a sonar. La nueva copa se juega en la Base Lunar. Elige tu equipo, ponte el casco y busca la lechera de tu color. ¡Te estamos esperando!"
        };

        GameObject storyRoot;
        readonly List<Image> storyDots = new List<Image>();
        TextMeshProUGUI storyCaption, chapterTitle, pageIndex;
        Button storyNext, storyBack, storyAuto, storyVoice;
        int storyPage;
        bool autoplay, voiced;
        float age, duration;
        AudioSource narrator, bells;
        RectTransform stage, horizon, left, right, relic, gleam;
        Image storyProgress, sky, night, star, leftPic, rightPic, propPic;
        readonly RectTransform[] lights = new RectTransform[12];
        readonly Image[] cast = new Image[12];
        readonly Image[] notes = new Image[4];
        readonly AudioClip[] chimes = new AudioClip[4];
        int noteCount;

        void BuildStory(Transform canvas)
        {
            storyRoot = Overlay(canvas, "Historia");
            storyRoot.GetComponent<Image>().color = new Color(.075f,.065f,.14f,.91f);
            var c = Panel(storyRoot.transform,"panel",CC,new Vector2(0,-7),new Vector2(820,524)).transform;
            WindowTitle(c,"La guerra de Lactalia","star",324);
            var frame = Img(c,"panel_dark",CC,new Vector2(0,84),new Vector2(752,290));
            sky = Img(frame.transform,"bg_soft",CC,Vector2.zero,new Vector2(738,276));
            sky.type = Image.Type.Simple;
            sky.preserveAspect = false;
            sky.gameObject.AddComponent<RectMask2D>();
            stage = sky.rectTransform;

            Image Pic(string label, float size)
            {
                var img = Rect(stage,label,CC,Vector2.zero,Vector2.one*size).gameObject.AddComponent<Image>();
                img.preserveAspect = true;
                img.raycastTarget = false;
                return img;
            }
            var bg = Pic("Islas", 820);
            horizon = bg.rectTransform;
            night = Img(stage,"dot",CC,Vector2.zero,new Vector2(910,380));
            night.sprite = null;
            night.preserveAspect = false;
            for(int i=0;i<lights.Length;i++)
                lights[i] = Img(stage,"dot",CC,Vector2.zero,Vector2.one*(3+i%4),new Color(1,.92f,.71f,.85f)).rectTransform;
            for(int i=0;i<4;i++)
                notes[i] = Img(stage,"dot",CC,new Vector2((i-1.5f)*34,52),Vector2.one*14,Gold);
            leftPic = Pic("Nata",228);
            left = leftPic.rectTransform;
            rightPic = Pic("Trufa",228);
            right = rightPic.rectTransform;
            star = Img(stage,"dot",CC,Vector2.zero,Vector2.one*132,new Color(1,.92f,.7f,.72f));
            gleam = star.rectTransform;
            propPic = Pic("Recuerdo",112);
            relic = propPic.rectTransform;
            for(int k=0;k<cast.Length;k++) cast[k] = Pic("Equipo "+k,116);

            chapterTitle = Text(c,"",23,TealDark,true,CC,new Vector2(0,-79),new Vector2(604,31));
            pageIndex = Text(c,"",16,BrownSoft,true,CC,new Vector2(321,-79),new Vector2(88,26));
            storyCaption = Text(c,"",20,Brown,false,CC,new Vector2(0,-128),new Vector2(734,78));
            storyCaption.textWrappingMode = TextWrappingModes.Normal;
            storyCaption.enableAutoSizing = true;
            storyCaption.fontSizeMin = 15;
            var track = Img(c,"pill_dark",CC,new Vector2(0,-174),new Vector2(698,5),new Color(1,1,1,.17f));
            storyProgress = Img(track.transform,"pill_teal",CC,Vector2.zero,new Vector2(698,5));
            storyProgress.type = Image.Type.Filled;
            storyProgress.fillMethod = Image.FillMethod.Horizontal;
            storyProgress.fillOrigin = 0;
            storyDots.Clear();
            for (int i=0;i<StoryText.Length;i++)
                storyDots.Add(Img(c,"dot",CC,new Vector2((i-6.5f)*19,-174),Vector2.one*9,BrownSoft));
            Button(c,"cream","Salir",null,CC,new Vector2(-319,-215),new Vector2(112,46),CloseStory,18);
            storyBack = Button(c,"cream","Anterior",null,CC,new Vector2(-189,-215),new Vector2(128,46),PreviousStory,18);
            storyVoice = Button(c,"brown","Con voz",null,CC,new Vector2(-44,-215),new Vector2(140,46),VoiceToggle,18);
            storyAuto = Button(c,"brown","Manual",null,CC,new Vector2(108,-215),new Vector2(136,46),AutoToggle,18);
            storyNext = Button(c,"teal","Siguiente","play",CC,new Vector2(285,-215),new Vector2(186,48),NextStory,20);
            narrator = storyRoot.AddComponent<AudioSource>();
            narrator.playOnAwake = false;
            narrator.priority = 10;
            narrator.spatialBlend = 0;
            bells = storyRoot.AddComponent<AudioSource>();
            bells.playOnAwake = false;
            bells.spatialBlend = 0;
            storyRoot.AddComponent<MilkStoryFader>().menu = this;
            storyRoot.SetActive(false);
        }

        void TryShowStoryFirstTime()
        {
            if (storyRoot == null || PlayerPrefs.GetInt(StoryKey, 0) == 1) return;
            if (loginRoot != null && loginRoot.activeSelf) return;
            if (MilkAccount.Profile == null) return;
            OpenStory();
        }

        void OpenStory()
        {
            storyPage = 0;
            autoplay = true;
            voiced = PlayerPrefs.GetInt(VoiceKey,1) == 1;
            storyRoot.SetActive(true);
            storyRoot.transform.SetAsLastSibling();
            MilkShowcase.Suppressed = true;
            ShowStoryPage();
        }

        void ShowStoryPage()
        {
            int p = storyPage;
            bool last = p == StoryText.Length-1;
            chapterTitle.text = StoryTitles[p];
            pageIndex.text = (p+1).ToString("00")+" / "+StoryText.Length;
            storyCaption.text = StoryText[p];
            for(int i=0;i<storyDots.Count;i++)
            {
                storyDots[i].color = i == p ? Gold : i < p ? Teal : new Color(.6f,.45f,.36f,.46f);
                storyDots[i].rectTransform.sizeDelta = Vector2.one*(i==p?15:9);
            }
            SetLabel(storyNext,last ? "¡A jugar!" : "Siguiente");
            SetStyle(storyNext,last ? "gold" : "teal");
            storyBack.interactable = p>0;
            SetLabel(storyAuto,autoplay ? "Automático" : "Manual");
            SetLabel(storyVoice,voiced ? "Con voz" : "Sin voz");

            int map = p==13 ? 3 : p==4 || p==10 || p==11 ? 2 : p==7 || p==8 || p==9 ? 1 : 0;
            var bg = horizon.GetComponent<Image>();
            bg.sprite = art.mapThumbs != null && art.mapThumbs.Length>map ? art.mapThumbs[map] : null;
            bg.enabled = bg.sprite;
            bool dark = (p>=2 && p<=5) || (p>=7 && p<=10) || last;
            night.color = dark ? new Color(.06f,.08f,.22f,.61f) : new Color(.25f,.14f,.11f,.29f);
            leftPic.sprite = art.Portraits[0];
            rightPic.sprite = art.CocoaPortraits[7];
            leftPic.enabled = p!=4 && p!=6 && p!=8;
            rightPic.enabled = p!=3 && p!=6 && p!=8;
            for(int i=0;i<cast.Length;i++)
            {
                cast[i].enabled = p==6;
                if(p==6) cast[i].sprite = (i<6 ? art.Portraits : art.CocoaPortraits)[i];
            }
            propPic.sprite = p switch
            {
                0 => S("logo"), 1 or 2 or 10 or 13 => null, 3 => art.canWhite, 4 => art.canBrown,
                5 => S("i_swords"), 6 => null, 7 or 8 or 9 or 12 => art.iconSnail,
                _ => art.canWhite
            };
            propPic.enabled = propPic.sprite;
            star.enabled = propPic.enabled && p!=0;
            if (p==5) propPic.color = Coral; else propPic.color = Color.white;
            age = 0;
            noteCount = 0;
            bells.Stop();
            narrator.Stop();
            narrator.clip = Resources.Load<AudioClip>("Voz/lactalia_"+(p+1).ToString("00"));
            duration = narrator.clip ? narrator.clip.length+.65f : Mathf.Max(6f,StoryText[p].Length/14f);
            narrator.mute = !voiced;
            if(narrator.clip) narrator.Play();
            TickStory(0);
        }
        void VoiceToggle()
        {
            voiced = !voiced;
            narrator.mute = !voiced;
            SetLabel(storyVoice,voiced ? "Con voz" : "Sin voz");
            PlayerPrefs.SetInt(VoiceKey,voiced?1:0);
        }
        void AutoToggle()
        {
            autoplay = !autoplay;
            SetLabel(storyAuto,autoplay ? "Automático" : "Manual");
            if (autoplay && age>=duration) ShowStoryPage();
        }
        void PreviousStory()
        {
            if(storyPage==0) return;
            storyPage--;
            ShowStoryPage();
        }
        void NextStory()
        {
            if (storyPage >= StoryText.Length-1) { CloseStory(); return; }
            storyPage++;
            ShowStoryPage();
        }
        void CloseStory()
        {
            narrator.Stop();
            bells.Stop();
            PlayerPrefs.SetInt(StoryKey,1);
            PlayerPrefs.Save();
            storyRoot.SetActive(false);
            MilkShowcase.Suppressed = false;
            RefreshAll();
        }

        // Pequeño motivo de campanas: tercera, quinta y octava. Se sintetiza una sola vez.
        void SoundNote(int n)
        {
            if (!chimes[n])
            {
                float freq = n switch { 0=>523.25f,1=>659.25f,2=>784f,_=>1046.5f };
                var data = new float[15435];
                for(int i=0;i<data.Length;i++)
                {
                    float t=i/22050f, a=2*Mathf.PI*freq*t;
                    data[i]=Mathf.Min(1,t*125)*Mathf.Exp(-8*t)*(.59f*Mathf.Sin(a)+.17f*Mathf.Sin(a*2.006f)+.07f*Mathf.Sin(a*3.15f));
                }
                var clip=AudioClip.Create("Campana "+n,data.Length,1,22050,false);
                clip.SetData(data,0);
                chimes[n]=clip;
            }
            bells.PlayOneShot(chimes[n],.38f);
        }

        internal void TickStory(float dt)
        {
            age+=dt;
            if (autoplay && age>duration && storyPage<StoryText.Length-1 && !narrator.isPlaying) { NextStory(); return; }
            int p=storyPage;
            float enter=1-Mathf.Pow(1-Mathf.Clamp01(age/.62f),3f);
            float t=Mathf.Clamp01(age/duration);
            storyProgress.fillAmount=(p+t)/StoryText.Length;
            float sway=Mathf.Sin(age*1.42f);
            storyCaption.alpha=chapterTitle.alpha=enter;
            horizon.localScale=Vector3.one*(1.02f+.09f*t);
            horizon.anchoredPosition=new Vector2((p%2==0 ? 1:-1)*(t-.5f)*52, (p==9?-1:p==11?1:0)*(t-.5f)*72);
            for(int i=0;i<lights.Length;i++)
                lights[i].anchoredPosition=new Vector2(-348+((i*193)%691)+9*Mathf.Sin(age*.75f+i),-144+Mathf.Repeat(i*91+age*(10+i%4*4),290));
            float separation = p==5 ? 218-102*t : p==10 ? 156-68*t : p==0 ? 236 : p==9 ? 158+72*t : 182;
            float x=separation+136*(1-enter);
            left.anchoredPosition=new Vector2(-x,-10+5*sway+(p==12?16*Mathf.Abs(Mathf.Sin(age*3)):0));
            right.anchoredPosition=new Vector2(x,-10-5*sway+(p==12?16*Mathf.Abs(Mathf.Cos(age*3)):0));
            left.localRotation=Quaternion.Euler(0,0,p==5 ? -9*t : -3*sway);
            right.localRotation=Quaternion.Euler(0,0,p==5 ? 9*t : 3*sway);
            float pulse=.96f+.04f*Mathf.Sin(age*2.2f);
            relic.anchoredPosition = gleam.anchoredPosition = new Vector2(p==3?94:p==4?-94:0,(p==9?73-150*t:0)+7*sway);
            relic.localScale=Vector3.one*enter*pulse*(p==0?2.44f:p==8?1.8f:1);
            gleam.localScale=Vector3.one*enter*pulse*(p==8?1.66f:1);
            if(p==6) for (int i=0;i<cast.Length;i++)
            {
                var r=cast[i].rectTransform;
                float k=Mathf.Clamp01((age-i*.045f)*2.7f);
                r.localScale=Vector3.one*k*(1+.04f*Mathf.Sin(age*3+i));
                r.anchoredPosition=new Vector2((i%6-2.5f)*114f,(i<6?66:-61)+4*Mathf.Sin(age*2+i)+(k-1)*38);
            }
            int total=p==13||p==1 ? 2 : p==2||p==10 ? 4 : 0;
            float delay=p==10?duration-2.5f:p==13?2.65f:1.25f;
            if(noteCount<total && age>=delay+.38f*noteCount) SoundNote(noteCount++);
            for(int i=0;i<notes.Length;i++)
            {
                notes[i].enabled=i<total;
                if(i>=total) continue;
                notes[i].color=i<noteCount ? Gold : new Color(1,1,1,.45f);
                float beat=Mathf.Clamp01(1-Mathf.Abs(age-delay-.38f*i)*3);
                notes[i].rectTransform.anchoredPosition=new Vector2((i-(total-1)*.5f)*30,p==10?103:14);
                notes[i].rectTransform.localScale=Vector3.one*(1+beat*.8f);
            }
        }

    }

    public class MilkStoryFader : MonoBehaviour
    {
        public MilkMenu menu;
        void Update() { if (menu != null) menu.TickStory(Time.unscaledDeltaTime); }
    }
}
