using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DMS5.Tho
{
    /// <summary>Editable rounded cream panel with a gold outline; never receives clicks.</summary>
    public sealed class ThoFestivalFrameGraphic : MaskableGraphic
    {
        [SerializeField] private Color fillColor=new Color(1f,0.96f,0.84f,0.98f);
        [SerializeField] private Color borderColor=new Color(0.80f,0.55f,0.18f,1f);
        [SerializeField, Range(0f,50f)] private float cornerRadius=24f;
        [SerializeField, Range(0f,20f)] private float borderThickness=6f;

        protected override void OnEnable() { base.OnEnable(); raycastTarget=false; }
        protected override void OnPopulateMesh(VertexHelper helper)
        {
            helper.Clear();
            Rect outer=rectTransform.rect;
            if(outer.width<=0f || outer.height<=0f)return;
            Fill(helper,Outline(outer,cornerRadius),borderColor);
            float inset=Mathf.Min(borderThickness,Mathf.Min(outer.width,outer.height)*0.25f);
            Rect inner=new Rect(outer.xMin+inset,outer.yMin+inset,
                outer.width-inset*2f,outer.height-inset*2f);
            Fill(helper,Outline(inner,Mathf.Max(0f,cornerRadius-inset)),fillColor);
        }
        private static List<Vector2> Outline(Rect r,float radius)
        {
            radius=Mathf.Clamp(radius,0f,Mathf.Min(r.width,r.height)*0.5f);
            var points=new List<Vector2>(28);
            Corner(r.xMax-radius,r.yMin+radius,-90f);
            Corner(r.xMax-radius,r.yMax-radius,0f);
            Corner(r.xMin+radius,r.yMax-radius,90f);
            Corner(r.xMin+radius,r.yMin+radius,180f);
            return points;
            void Corner(float x,float y,float begin)
            {
                for(int i=0;i<=6;i++)
                {
                    float angle=(begin+i*15f)*Mathf.Deg2Rad;
                    points.Add(new Vector2(x+Mathf.Cos(angle)*radius,y+Mathf.Sin(angle)*radius));
                }
            }
        }
        private static void Fill(VertexHelper helper,List<Vector2> points,Color color)
        {
            int start=helper.currentVertCount;
            Vector2 center=Vector2.zero;
            foreach(var point in points)center+=point;
            center/=points.Count;
            Add(center);
            foreach(var point in points)Add(point);
            for(int i=0;i<points.Count;i++)
                helper.AddTriangle(start,start+1+i,start+1+(i+1)%points.Count);
            void Add(Vector2 point)
            {
                var vertex=UIVertex.simpleVert;
                vertex.position=point;vertex.color=color;
                helper.AddVert(vertex);
            }
        }
    }
}
