using Godot;
using Nolan.Game.Interface;
using Nolan.Core.Winter;
using static Nolan.Game.Interface.Ui;

namespace Nolan.Game.Winter;

// 点位按诺岚二十城关系图重绘。边界、山林及支流只作试演示意。
internal static class Gazetteer
{
    public static readonly Vector2[] Cities = Points(1540,1046,1315,658,2134,1359,2524,1349,1394,1224,
        987,1236,1164,1529,1645,1232,528,548,708,840,967,864,725,1130,
        1212,416,1728,411,1905,625,1632,740,1990,1162,2326,1193,2076,1484,2264,1609);
    public static readonly Vector2[][] Rims =
    [
        Points(323,789,363,656,368,530,433,473,490,447,631,477,740,417,836,435,965,368,1102,414,1228,344,1325,374,1428,359),
        Points(1428,359,1474,376,1544,426,1620,354,1704,345,1783,365,1929,424,2004,424,2078,511,2164,508,2209,524,2250,610,2300,671,2252,739,2279,849),
        Points(2279,849,2367,895,2396,1046,2462,1092,2547,1141,2590,1238,2569,1306,2608,1359,2568,1413,2618,1488,2555,1536,2411,1580,2348,1698,2235,1742),
        Points(2235,1742,2073,1701,1969,1723,1923,1631,1831,1674,1711,1613,1648,1708,1528,1745,1428,1675,1311,1733,1204,1667,1098,1691,1008,1602,900,1626,806,1556,718,1577),
        Points(718,1577,640,1471,524,1501,486,1409,397,1366,428,1220,329,1165,362,1062,313,986,375,904,323,789)
    ];
    public static readonly Vector2[] Ring=Rims.SelectMany(x=>x.SkipLast(1)).ToArray();
    public static readonly Vector2[] River=Points(0,508,210,552,289,545,405,612,507,639,585,733,709,840,817,814,967,864,
        1090,930,1190,960,1304,922,1411,997,1540,1046,1645,1232,1744,1287,1845,1237,1973,1318,2070,1322,2134,1359,
        2239,1324,2347,1380,2418,1366,2524,1349,2880,1276);
    public static readonly Vector2[][] Rails =
    [
        Points(1394,1224,1448,1157,1468,1099,1540,1046,1468,921,1329,774,1340,710,1315,658),
        Points(725,1130,793,1060,825,1005,875,960,887,909,967,864)
    ];
    public static readonly Vector2[][] Areas =
    [
        Points(836,435,879,642,852,935,831,1057,896,1123,718,1577),
        Points(879,642,1012,713,1134,651,1252,568,1320,582,1426,544,1490,641,1408,948,1218,1050,1173,1108,992,1128,896,1123),
        Points(1428,359,1426,544),Points(1490,641,1721,725,1846,989,1765,1053,1558,972,1408,948),
        Points(1173,1108,1182,1338,1486,1578,1574,1708),Points(1218,1050,1512,1289,1634,1232,1756,1137,1765,1053),
        Points(1574,1708,1783,1340,1756,1137),Points(1846,989,2012,950,2148,1098,2355,1335,2547,1141),
        Points(1783,1340,1885,1292,1978,1207,2148,1098),Points(1885,1292,2097,1427,2355,1388,2501,1548),
        Points(879,642,641,778,485,908,313,986), Points(362,1062,831,1057),
        Points(1721,725,2013,481),Points(2012,950,2160,930,2279,849)
    ];
    internal static Vector2[] Points(params float[] a) => Enumerable.Range(0,a.Length/2).Select(i=>new Vector2(a[i*2],a[i*2+1])).ToArray();
    public static Vector2 Origin => new(1465,1040);
}

internal sealed class WinterCamera
{
    public Vector2 Pan;
    public float Zoom=1;
    public void Reset(){ Pan=Vector2.Zero;Zoom=1; }
}

internal partial class Atlas : Control
{
    private WinterCamera _cam = null!;
    private Ui _u=null!;
    private CityView[] _cities=[];
    public Color[]? CityTones { get; set; }
    private Action<int> _open=null!;
    private int _selected=-1, _hover=-1;
    private Vector2? _drag;
    private Vector2[] _anchors=[];
    private Rect2[] _names=[];
    private static readonly Color Lichen=new("87c8af"),Water=new("5f97a7"),Trail=new("bb9670"),Outline=new("a59368"),
        Faint=new("2a424b"), Outside=new("152d37");
    public void Setup(WinterCamera cam,Ui ui,CityView[] cities,int selected,Action<int> open)
    {
        (_cam,_u,_cities,_selected,_open)=(cam,ui,cities,selected,open);
        ClipContents=true; MouseFilter=MouseFilterEnum.Stop;
        MouseExited+=()=>{_hover=-1;_drag=null;QueueRedraw();};
        QueueRedraw();
    }
    private Vector2 Point(Vector2 raw) => Size*.5f+_cam.Pan+
        (raw-Gazetteer.Origin)*new Vector2(Size.X/2820,Size.Y/1630)*_cam.Zoom;
    private void MoveBy(Vector2 amount)
    {
        var stop=Size*(.2f+.42f*(_cam.Zoom-1));
        _cam.Pan=(_cam.Pan+amount).Clamp(-stop,stop);
        QueueRedraw();
    }
    public void ChangeZoom(float amount,Vector2? at=null)
    {
        var z=_cam.Zoom;
        _cam.Zoom=Math.Clamp(z*amount,.85f,3.25f);
        MoveBy(((at??Size*.5f)-Size*.5f-_cam.Pan)*(1-_cam.Zoom/z));
    }
    public void Move(double time,bool edges)
    {
        if(_drag!=null || !GetWindow().HasFocus())return;
        Vector2 dir=new((Input.IsKeyPressed(Key.A)?1:0)-(Input.IsKeyPressed(Key.D)?1:0),
            (Input.IsKeyPressed(Key.W)?1:0)-(Input.IsKeyPressed(Key.S)?1:0));
        if(edges && GetViewport().GuiGetHoveredControl()==this)
        {
            var p=GetLocalMousePosition();
            if(p.X<10)dir.X++; if(p.X>Size.X-10)dir.X--;
            if(p.Y<8)dir.Y++; if(p.Y>Size.Y-8)dir.Y--;
        }
        if(dir!=Vector2.Zero)MoveBy(dir.Normalized()*(float)Math.Min(time,.05)*464);
    }
    private int FindCity(Vector2 cursor)
    {
        for(int i=0;i<_anchors.Length;i++)
            if(cursor.DistanceSquaredTo(_anchors[i])<130)return i;
        for(int i=0;i<_names.Length;i++)
            if(_names[i].HasArea() && _names[i].HasPoint(cursor))return i;
        for(int i=0;i<_anchors.Length;i++)
            if(cursor.DistanceSquaredTo(_anchors[i])<275)return i;
        return -1;
    }
    public override void _GuiInput(InputEvent ev)
    {
        if(ev is InputEventMouseMotion m)
        {
            if(_drag is {} before){MoveBy(m.Position-before); _drag=m.Position;}
            int i=FindCity(m.Position);
            if(i!=_hover){ _hover=i;MouseDefaultCursorShape=i==-1?CursorShape.Arrow:CursorShape.PointingHand;QueueRedraw();}
        }
        if(ev is not InputEventMouseButton b)return;
        if(b.ButtonIndex==MouseButton.Middle)_drag=b.Pressed?b.Position:null;
        if(!b.Pressed)return;
        if(b.ButtonIndex==MouseButton.WheelUp)ChangeZoom(1.17f,b.Position);
        if(b.ButtonIndex==MouseButton.WheelDown)ChangeZoom(1/1.17f,b.Position);
        if(b.ButtonIndex==MouseButton.Left && FindCity(b.Position) is int which && which>=0)_open(which);
    }
    // 每次缩放和拖动先放钉位，后排地名。长名优先，点文字和圆点应找到同一城。
    private Rect2[] ArrangeLabels()
    {
        var bounds=new Rect2(Vector2.Zero,Size).Grow(-2);
        Rect2[] rectangles=new Rect2[_anchors.Length];
        var pins=_anchors.Select(p=>new Rect2(p-new Vector2(11,11),new Vector2(22,22))).ToArray();
        var placed=new List<Rect2>();
        foreach(int i in Enumerable.Range(0,_anchors.Length)
            .Where(n=>bounds.Grow(6).HasPoint(_anchors[n])).OrderByDescending(n=>_cities[n].Name.Length))
        {
            var p=_anchors[i];
            float width=_cities[i].Name.Length*(i<5?19:15)+14;
            Vector2 size=new(width,25);
            bool above=i is 1 or 2 or 5 or 9 or 10 or 14 or 16 or 18;
            bool Fit(float dx,float dy)
            {
                var r=new Rect2((p+new Vector2(dx,dy)).Round(),size);
                if(!bounds.Encloses(r))return false;
                foreach(var other in placed)if(other.Intersects(r))return false;
                foreach(var pin in pins)if(pin.Intersects(r))return false;
                rectangles[i]=r;
                placed.Add(r.Grow(3));
                return true;
            }
            bool Vertical(float dx)=>Fit(dx,above?-38:13) || Fit(dx,above?13:-38);
            if(Vertical(-width/2) || Vertical(-width*.27f) || Vertical(-width*.73f) ||
                Fit(14,-12) || Fit(-width-14,-12) || Vertical(-8) || Vertical(8-width))continue;
            bool found=false;
            for(float dy=30;dy<=160 && !found;dy+=15)
                for(float dx=0;dx<dy*1.6f && !found;dx+=16)
                    found=Fit(-width/2+dx,dy) || Fit(-width/2-dx,dy) ||
                        Fit(-width/2+dx,-dy-25) || Fit(-width/2-dx,-dy-25);
        }
        return rectangles;
    }
    internal bool CanPickLabels()=>_names.Length==20 && _names.Select((r,i)=>
        r.HasArea() && FindCity(r.GetCenter())==i && FindCity(_anchors[i])==i).All(v=>v);

    public override void _Draw()
    {
        if(_cam==null)return;
        DrawRect(new Rect2(Vector2.Zero,Size),Outside);
        // 同一镜头下重绘地形、山脊、河道、线路和钉位，文字保持屏幕字号。
        var land=Gazetteer.Ring.Select(Point).ToArray();
        DrawColoredPolygon(land,new Color("344e4e"));
        for(int a=-4;a<=34;a++)
        {
            DrawLine(Point(new(a*100,-1200)),Point(new(a*100,3500)),new Color(Gold,.045f));
            DrawLine(Point(new(-1500,a*100)),Point(new(4400,a*100)),new Color(Gold,.045f));
        }
        var random=new Random(1914);
        for(int i=0;i<1150;i++)
        {
            var p=new Vector2(random.Next(320,2580),random.Next(350,1700));
            var pos=Point(p);
            if(!Geometry2D.IsPointInPolygon(pos,land))continue;
            var size=_cam.Zoom;
            if(p.Y<520 || p.X>1660 && p.Y<780)
            {
                if(i%3!=0)continue;
                Vector2 peak=pos+new Vector2(0,-11)*size;
                DrawColoredPolygon([pos+new Vector2(-8,0)*size,peak,pos+new Vector2(9,0)*size],new Color("516669"));
                DrawPolyline([pos+new Vector2(-8,0)*size,peak,pos+new Vector2(8,0)*size],new Color(Paper,.25f),1,true);
                DrawLine(peak,pos+new Vector2(1,0)*size,Faint,1,true);
            }
            else if(p.X<870 || p.X<1170 && p.Y<930)
            {
                DrawColoredPolygon([pos+new Vector2(-3,0)*size,pos+new Vector2(0,-8)*size,pos+new Vector2(3,0)*size],new Color("213f3e"));
                DrawLine(pos,pos+Vector2.Up*7*size,new Color(Lichen,.35f),1,true);
            }
            else
            {
                for(int j=0;j<3;j++)DrawLine(pos+Vector2.Down*j*2*size,pos+new Vector2(7,j*2-3)*size,new Color(Gold,.09f));
            }
        }
        foreach(var a in Gazetteer.Areas)DrawPolyline(a.Select(Point).ToArray(),new Color("6e7a68"),1,true);
        DrawPolyline(land.Append(land[0]).ToArray(),Outline,2,true);
        var river=Gazetteer.River.Select(Point).ToArray();
        DrawPolyline(river,Water.Darkened(.36f),8*_cam.Zoom,true); DrawPolyline(river,Water,4*_cam.Zoom,true);
        foreach(var line in Gazetteer.Rails)
        {
            var pts=line.Select(Point).ToArray();
            DrawPolyline(pts,new Color("172931"),6,true);
            DrawPolyline(pts,Trail,2,true);
            for(int j=1;j<pts.Length;j++)DrawDashedLine(pts[j-1],pts[j],CreamColor,2,6,false,true);
        }
        _anchors=Gazetteer.Cities.Select(Point).ToArray();
        _names=ArrangeLabels();
        for(int i=0;i<_names.Length;i++)
        {
            var r=_names[i];
            if(!r.HasArea())continue;
            var p=_anchors[i];var end=p.Clamp(r.Position,r.End);
            if(p.DistanceSquaredTo(end)>18*18)
            {
                DrawLine(p,end,DarkColor,3,true);
                DrawLine(p,end,new Color(CreamColor,.82f),1,true);
            }
        }
        for(int i=0;i<_anchors.Length;i++)
        {
            var selected=i==_selected || i==_hover;
            var p=_anchors[i];
            if(selected || i==4)DrawArc(p,13,0,Mathf.Tau,32,i==4?Gold:Lichen,1.5f,true);
            DrawCircle(p,CityTones!=null?10:i<5?8:5,DarkColor);
            DrawCircle(p,CityTones!=null?7:i<5?5:3,CityTones?[i]??(selected?Lichen:i==4?Gold:i<5?new Color("dc956b"):CreamColor));
            if(i==0)
            {
                var star=Enumerable.Range(0,10).Select(j=>p+Vector2.Up.Rotated(j*Mathf.Pi/5)*(j%2==0?12:5)).ToArray();
                DrawColoredPolygon(star,CityTones?[i]??Gold);
            }
            var rect=_names[i];
            if(!rect.HasArea())continue;
            DrawRect(rect,selected ? new Color("246454") : new Color(DarkColor,i<5 || CityTones!=null?.87f:.57f));
            if(CityTones!=null)DrawLine(rect.End-Vector2.Right*rect.Size.X,rect.End,CityTones[i],2.5f);
            DrawString(i<5?_u.Serif:_u.Body,rect.Position+new Vector2(0,18),_cities[i].Name,HorizontalAlignment.Center,
                rect.Size.X,i<5?18:14,i==4 || selected?Gold:Paper);
        }
    }
    private static readonly Color DarkColor=new("0c1d24"), CreamColor=new("dac89d");
}

internal partial class BorderArt : Control
{
    private Ui _ui=null!;
    private Action<int> _pick=null!;
    private int[] _done=[];
    private int _hover=-1;
    public void Setup(Ui ui,int[] done,Action<int> pick)
    {
        (_ui,_done,_pick)=(ui,done,pick);
        MouseExited+=()=>{_hover=-1;QueueRedraw();};
    }
    private Vector2 P(Vector2 v)=> (v-Gazetteer.Origin)*new Vector2(Size.X/2650,Size.Y/1640)+Size*.5f;
    private int Find(Vector2 p)
    {
        int best=-1;float distance=1800;
        for(int i=0;i<5;i++)
        {
            var a=Gazetteer.Rims[i];
            for(int j=1;j<a.Length;j++)
            {
                float d=Geometry2D.GetClosestPointToSegment(p,P(a[j-1]),P(a[j])).DistanceSquaredTo(p);
                if(d<distance){best=i;distance=d;}
            }
        }
        return best;
    }
    public override void _GuiInput(InputEvent ev)
    {
        if(ev is InputEventMouseMotion m)
        {
            int k=Find(m.Position);
            if(k!=_hover){_hover=k; MouseDefaultCursorShape=k<0?CursorShape.Arrow:CursorShape.PointingHand;QueueRedraw();}
        }
        if(ev is InputEventMouseButton {Pressed:true,ButtonIndex:MouseButton.Left} b)
        {
            int k=Find(b.Position);if(k>=0)_pick(k);
        }
    }
    public override void _Draw()
    {
        if(_ui==null)return;
        DrawColoredPolygon(Gazetteer.Ring.Select(P).ToArray(),new Color("20383f"));
        foreach(var line in Gazetteer.Areas)DrawPolyline(line.Select(P).ToArray(),new Color("45595b"),1,true);
        DrawPolyline(Gazetteer.River.Select(P).ToArray(),new Color("517984"),2,true);
        for(int i=0;i<5;i++)
        {
            var path=Gazetteer.Rims[i].Select(P).ToArray();
            var c=_hover==i?Paper:_done.Contains(i)?Gold:i==0 || _done.Contains(0)?new Color("84c6b3"):new Color("667981");
            DrawPolyline(path,c,i==_hover?6:_done.Contains(i)?4:2,true);
            var p=path[path.Length/2];
            DrawCircle(p,19,new Color("10232c"));
            DrawArc(p,19,0,Mathf.Tau,48,c,1.6f,true);
            DrawString(_ui.Roman,p+new Vector2(-19,6),new[]{"I","II","III","IV","V"}[i],HorizontalAlignment.Center,38,17,c);
        }
        foreach(var city in Gazetteer.Cities)DrawCircle(P(city),2,new Color(Soft,.7f));
        DrawCircle(P(Gazetteer.Cities[4]),5,Gold);
        DrawString(_ui.Serif,P(Gazetteer.Cities[4])+new Vector2(12,6),"白榆",HorizontalAlignment.Left,90,17,Paper);
    }
}
