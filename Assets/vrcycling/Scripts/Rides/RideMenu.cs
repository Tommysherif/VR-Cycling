using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.UI;
using Object=UnityEngine.Object;

// A single UI tree receives mouse and tracked ray events. The route images
// are first-person renders from the same meshes used on the ride.
public sealed class RideMenu : System.IDisposable
{
    public readonly Canvas Canvas;
    readonly RideLauncher owner;
    readonly Font font;
    readonly CanvasScaler scaler;
    readonly RectTransform menu, hud, controls;
    readonly Texture2D shade;
    readonly RawImage hero;
    readonly Image[] borders=new Image[5];
    readonly Text[] captions=new Text[5];
    readonly Text title, subtitle, detail, pace, pulse;
    readonly RectTransform dial;
    int lastTenths=-1, lastPulse=-1;
    readonly GameObject deviceActions;
    readonly string[] names={"灯塔海岸","晨雾森林","雪岭公路","红岩峡谷","蓝湾夜桥"};
    readonly string[] english={"LIGHTHOUSE COAST","MISTWOOD TRAIL","ALPINE PASS","RED ROCK VALLEY","HARBOUR LIGHTS"};
    readonly string[] descriptions={"海滨公路    /    棕榈与帆影","林间碎石路    /    晨雾与松林","山间公路    /    积雪与湖谷","荒漠公路    /    落日与风车","跨海高架    /    灯火与天际线"};
    readonly Color accent=RideWorld.Hex("CDFA66"), ink=RideWorld.Hex("111F27"), grey=RideWorld.Hex("D4E0E5");
    Camera attached;
    bool xr;

    public RideMenu(RideLauncher owner)
    {
        this.owner=owner;
        font=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei","Microsoft YaHei UI","Noto Sans CJK SC","Droid Sans Fallback","Arial"},28);
        var root=new GameObject("Ride selection and instruments",typeof(RectTransform),typeof(Canvas),
            typeof(CanvasScaler),typeof(GraphicRaycaster),typeof(TrackedDeviceGraphicRaycaster));
        Canvas=root.GetComponent<Canvas>();
        scaler=root.GetComponent<CanvasScaler>();
        scaler.referenceResolution=new Vector2(1600,900);
        scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
        menu=Rect(root.transform,"Routes",0,0,1600,900);
        Stretch(menu);
        var back=Block(menu,0,0,1600,900,ink);
        Stretch(back.rectTransform);
        hero=Picture(menu,0,0,1600,900,null);
        var fit=hero.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectRatio=16f/9; fit.aspectMode=AspectRatioFitter.AspectMode.EnvelopeParent;
        // Darken only the margins under the text, keeping the road in view.
        shade=new Texture2D(64,64,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
        for(int i=0;i<64;i++) for(int j=0;j<64;j++)
        {
            float u=i/63f, v=j/63f;
            float alpha=Mathf.Max(1-Mathf.SmoothStep(0,1,v/.57f),
                Mathf.Max(.7f*Mathf.Pow(1-u,3),.5f*Mathf.Pow(v,9)));
            shade.SetPixel(i,j,new Color(.025f,.067f,.092f,alpha));
        }
        shade.Apply(false,true);
        Stretch(Picture(menu,0,0,1600,900,shade).rectTransform);

        for(int i=0;i<3;i++)
        {
            var stripe=Block(menu,-720+i*13,382,8,29,accent);
            stripe.rectTransform.localRotation=Quaternion.Euler(0,0,-23);
        }
        Label(menu,"自由骑行    /    FREE RIDE",-665,382,570,42,23,Color.white,true);
        subtitle=Label(menu,"",-726,180,760,42,22,accent,true);
        title=Label(menu,"",-732,102,710,102,76,Color.white,true);
        detail=Label(menu,"",-724,26,800,46,24,Color.white);
        Label(menu,"选择路线",-724,-92,406,45,24,Color.white,true);
        Label(menu,"数字键 1 – 5   快速选景",182,-92,542,45,19,grey,false,TextAnchor.MiddleRight);
        for(int i=0;i<5;i++)
        {
            int index=i;
            float center=(i-2)*294;
            var edge=borders[i]=Block(menu,center,-209,274,159,ink);
            Click(edge,()=>owner.Select(index));
            Picture(edge.transform,0,0,266,151,GetPhoto(i));
            Block(edge.transform,0,-51,266,49,new Color(.02f,.055f,.09f,.82f)).raycastTarget=false;
            captions[i]=Label(edge.transform,"0"+(i+1)+"   "+names[i],-114,-51,230,44,21,Color.white,true);
        }
        controls=Rect(menu,"Start controls",0,-364,1460,97);
        Button(controls,"电脑模拟    ↵",-564,0,318,74,accent,ink,()=>owner.Begin(false),27);
        Button(controls,"VR 自行车    V",-210,0,319,74,Color.white,ink,()=>owner.Begin(true),26);
        Label(controls,"Tab  隐藏仪表      /      Esc  返回选景",0,17,724,34,20,Color.white,true,TextAnchor.MiddleRight);
        Label(controls,"VR 骑行时，点击速度连接单车，点击心率连接心率带",0,-16,724,32,18,grey,false,TextAnchor.MiddleRight);

        hud=Rect(root.transform,"Instruments",0,0,1600,900);
        Stretch(hud);
        dial=Rect(hud,"Ride dial",0,0,RideDial.Width,RideDial.Height);
        dial.anchorMin=dial.anchorMax=new Vector2(0,1);
        dial.gameObject.AddComponent<RideDial>().raycastTarget=false;
        // Align the numerals with the icons, accounting for the font's descenders.
        const float readingY=7;
        pace=Label(dial,"",-RideDial.Width*.5f+RideDial.ValueInset,readingY,140,52,36,Color.white,true);
        pulse=Label(dial,"",RideDial.Split+RideDial.ValueInset,readingY,122,52,36,Color.white,true);
        pace.name="Speed";
        pulse.name="Heart rate";
        // In VR the readings themselves are the pointer targets. Keyboard
        // shortcuts B and H continue to work even with instruments hidden.
        var actions=Rect(dial,"Device actions",0,0,RideDial.Width,RideDial.Height);
        deviceActions=actions.gameObject;
        MetricAction(actions,"Wattbike",-RideDial.Width*.5f,RideDial.Split,pace,owner.ConnectBike);
        MetricAction(actions,"Heart monitor",RideDial.Split,RideDial.Width*.5f,pulse,owner.ConnectHeart);
        hud.gameObject.SetActive(false);
    }

    public void Attach(Camera view,bool headset)
    {
        if(attached==view && xr==headset) return;
        attached=view; xr=headset;
        var t=(RectTransform)Canvas.transform;
        if(headset)
        {
            Canvas.renderMode=RenderMode.WorldSpace;
            Canvas.worldCamera=view;
            scaler.uiScaleMode=CanvasScaler.ScaleMode.ConstantPixelSize;
            t.SetParent(view.transform,false);
            t.localPosition=new Vector3(0,0,1.38f);
            t.localRotation=Quaternion.identity;
            t.localScale=Vector3.one*.00125f;
            t.sizeDelta=new Vector2(1600,900);
        }
        else
        {
            t.SetParent(null,false);
            Canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            Canvas.worldCamera=null;
            t.localScale=Vector3.one;
            scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
        }
        Canvas.sortingOrder=31000;
    }

    Texture2D GetPhoto(int i) => Resources.Load<Texture2D>("RideViews/"+(RideRoute)i);
    public void Select(int index)
    {
        hero.texture=GetPhoto(index);
        title.text=names[index];
        subtitle.text="0"+(index+1)+"    /    "+english[index];
        detail.text=descriptions[index]+"    /    无限循环";
        for(int i=0;i<5;i++)
        {
            borders[i].color=index==i?accent:new Color(.85f,.93f,1,.32f);
            captions[i].color=index==i?accent:Color.white;
        }
    }
    public void Choose()
    {
        Canvas.gameObject.SetActive(true);
        menu.gameObject.SetActive(true); hud.gameObject.SetActive(false);
        controls.gameObject.SetActive(true);
        if(EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
    }
    public void Hide()=>Canvas.gameObject.SetActive(false);
    public void Busy() { controls.gameObject.SetActive(false); detail.text="正在准备路线…"; }
    public void Error()=>detail.text="场景加载失败，请检查 Unity 控制台。";
    public void Ride()
    {
        menu.gameObject.SetActive(false); hud.gameObject.SetActive(true);
        deviceActions.SetActive(owner.UsingBike);
        float margin=xr?68:30;
        dial.anchoredPosition=new Vector2(margin+RideDial.Width*.5f,-margin-RideDial.Height*.5f);
        lastTenths=lastPulse=-1;
        if(EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
        Refresh();
    }

    static void MetricAction(RectTransform parent,string name,float start,float end,Text value,UnityEngine.Events.UnityAction handler)
    {
        var area=Block(parent,(start+end)*.5f,0,end-start,RideDial.Height,Color.clear);
        area.name=name;
        Click(area,handler);
        var button=area.GetComponent<Button>();
        button.targetGraphic=value;
        var colors=button.colors;
        colors.highlightedColor=RideWorld.Hex("C9F76C");
        colors.pressedColor=RideWorld.Hex("94CE58");
        button.colors=colors;
    }

    public void ToggleInstruments()
    {
        hud.gameObject.SetActive(!hud.gameObject.activeSelf);
        if(hud.gameObject.activeSelf) Refresh();
    }
    public void Refresh()
    {
        if(!hud.gameObject.activeSelf) return;
        int tenths=Mathf.RoundToInt(owner.Motion.Speed*36f);
        if(tenths!=lastTenths)
        {
            lastTenths=tenths;
            pace.fontSize=tenths>=1000 ? 29 : 36;
            pace.text=(tenths/10f).ToString("0.0",System.Globalization.CultureInfo.InvariantCulture)
                +" <size=17><color=#D2DEE6>km/h</color></size>";
        }
        int bpm=owner.DisplayBpm??0;
        if(bpm!=lastPulse)
        {
            lastPulse=bpm;
            pulse.text=(bpm>0?bpm.ToString():"—")+" <size=17><color=#D2DEE6>bpm</color></size>";
        }
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin=Vector2.zero; rt.anchorMax=Vector2.one;
        rt.offsetMin=rt.offsetMax=Vector2.zero;
    }
    static RectTransform Rect(Transform parent,string name,float x,float y,float w,float h)
    {
        var rt=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;
        rt.SetParent(parent,false); rt.anchoredPosition=new Vector2(x,y); rt.sizeDelta=new Vector2(w,h);
        return rt;
    }
    static RawImage Picture(Transform p,float x,float y,float w,float h,Texture2D tex)
    {
        var img=Rect(p,"Photograph",x,y,w,h).gameObject.AddComponent<RawImage>();
        img.texture=tex; img.raycastTarget=false; return img;
    }
    static Image Block(Transform p,float x,float y,float w,float h,Color color)
    {
        var img=Rect(p,"Panel",x,y,w,h).gameObject.AddComponent<Image>();
        img.color=color; return img;
    }
    Text Label(Transform p,string text,float left,float y,float w,float h,int size,Color color,bool bold=false,TextAnchor anchor=TextAnchor.MiddleLeft)
    {
        var label=Rect(p,"Label",left+w/2,y,w,h).gameObject.AddComponent<Text>();
        label.font=font; label.fontSize=size; label.text=text; label.color=color;
        label.raycastTarget=false; label.alignment=anchor; label.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;
        label.horizontalOverflow=HorizontalWrapMode.Overflow; label.verticalOverflow=VerticalWrapMode.Overflow;
        return label;
    }
    static void Click(Image image,UnityEngine.Events.UnityAction action)
    {
        var b=image.gameObject.AddComponent<Button>();
        b.targetGraphic=image; b.navigation=new Navigation{mode=Navigation.Mode.None};
        var colors=b.colors; colors.highlightedColor=new Color(.75f,.88f,.95f); colors.pressedColor=new Color(.6f,.72f,.77f); b.colors=colors;
        b.onClick.AddListener(action);
    }
    Text Button(Transform p,string text,float x,float y,float w,float h,Color bg,Color fg,UnityEngine.Events.UnityAction action,int size)
    {
        var img=Block(p,x,y,w,h,bg); img.name=text;
        Click(img,action);
        return Label(img.transform,text,-w/2,0,w,h,size,fg,true,TextAnchor.MiddleCenter);
    }
    public void Dispose()
    {
        if(Canvas) Object.Destroy(Canvas.gameObject);
        Object.Destroy(font); Object.Destroy(shade);
    }
}
