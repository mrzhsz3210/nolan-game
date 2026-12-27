using Godot;
using Nolan.Core.Winter.Politics;

namespace Nolan.Game.Winter;

// 一张图只画本地三种意见。不在标签、悬停文字、结果通知或无障碍名称里透露后台比例。
internal partial class DistrictPie : Control
{
    public static readonly Color Imperial=new("f2c477"),Princess=new("69c9b4"),Independent=new("91a5bd");
    private ElmPie? _pie;
    public void Paint(ElmPie pie)
    {
        _pie=pie;
        MouseFilter=MouseFilterEnum.Ignore;
        QueueRedraw();
    }
    public override void _Draw()
    {
        if(_pie==null)return;
        var center=Size/2;
        float r=Math.Min(center.X,center.Y)-6;
        float angle=-Mathf.Pi*.5f;
        var border=new Color("132530");
        DrawCircle(center,r+4,border);
        DrawArc(center,r+3,0,Mathf.Tau,128,new Color("8b8067"),1.5f,true);
        void Wedge(decimal amount,Color shade)
        {
            if(amount<=0)return;
            if(amount==100){DrawCircle(center,r,shade,true,-1,true);return;}
            int steps=(int)amount+2;
            float sweep=(float)amount*.01f*Mathf.Tau;
            var fan=new Vector2[steps+2];
            fan[0]=center;
            for(int i=0;i<=steps;i++)fan[i+1]=center+Vector2.FromAngle(angle+sweep*i/steps)*r;
            if(sweep>.00001f)DrawColoredPolygon(fan,shade);
            DrawLine(center,fan[1],border,1.5f,true);
            angle+=sweep;
        }
        Wedge(_pie.Oswin,Imperial);
        Wedge(_pie.Ilena,Princess);
        Wedge(_pie.Neutral,Independent);
    }
}
