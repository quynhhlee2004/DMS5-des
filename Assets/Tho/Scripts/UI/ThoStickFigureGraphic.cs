using UnityEngine;
using UnityEngine.UI;

namespace DMS5.Tho
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ThoStickFigureGraphic : MaskableGraphic
    {
        [SerializeField, Range(0.02f, 0.30f)] private float padding = 0.16f;
        [SerializeField, Range(2f, 30f)] private float lineThickness = 18f;
        [SerializeField, Range(8f, 60f)] private float headRadius = 33f;
        private Vector2[] points;
        private readonly int[,] bones = { {11,12}, {11,23}, {12,24}, {23,24},
            {11,13}, {13,15}, {12,14}, {14,16}, {23,25}, {25,27}, {24,26}, {26,28} };

        public void Show(ThoPoseTemplate pose)
        {
            points = pose?.landmarks;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (points == null || points.Length < 33) return;
            int[] indices = {0,11,12,13,14,15,16,23,24,25,26,27,28};
            Vector2 min = new Vector2(float.MaxValue,float.MaxValue), max = new Vector2(float.MinValue,float.MinValue);
            foreach (int i in indices) { min = Vector2.Min(min,points[i]); max = Vector2.Max(max,points[i]); }
            Rect r = rectTransform.rect;
            float w = Mathf.Max(1f,r.width*(1f-2f*padding));
            float h = Mathf.Max(1f,r.height*(1f-2f*padding));
            // A little extra head room keeps the circle away from the oval outline.
            float spanX = Mathf.Max(0.1f,max.x-min.x);
            float spanY = Mathf.Max(0.1f,max.y-min.y);
            float scale = Mathf.Min(w/spanX,h/(spanY+0.12f));
            Vector2 center = (min+max)*0.5f;
            Vector2 origin = r.center;
            Vector2[] projected = new Vector2[33];
            for (int i=0;i<33;i++) projected[i] = origin + new Vector2((points[i].x-center.x)*scale, -(points[i].y-center.y)*scale);
            float radius = lineThickness*0.5f;
            for (int i=0;i<bones.GetLength(0);i++)
            {
                int a=bones[i,0], b=bones[i,1];
                Segment(vh,projected[a],projected[b],radius);
                Circle(vh,projected[a],radius,10);
                Circle(vh,projected[b],radius,10);
            }
            float head = Mathf.Min(headRadius,Mathf.Max(15f,scale*0.15f));
            Circle(vh,projected[0],head,20);
        }

        private void Segment(VertexHelper vh,Vector2 a,Vector2 b,float halfWidth)
        {
            Vector2 d=b-a; if(d.sqrMagnitude<0.0001f)return;
            Vector2 n=new Vector2(-d.y,d.x).normalized*halfWidth;
            int start=vh.currentVertCount;
            Add(vh,a+n);Add(vh,a-n);Add(vh,b-n);Add(vh,b+n);
            vh.AddTriangle(start,start+1,start+2);vh.AddTriangle(start,start+2,start+3);
        }
        private void Circle(VertexHelper vh,Vector2 c,float radius,int steps)
        {
            int start=vh.currentVertCount;Add(vh,c);
            for(int i=0;i<=steps;i++)
            {
                float angle=i*2f*Mathf.PI/steps;
                Add(vh,c+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*radius);
            }
            for(int i=0;i<steps;i++)vh.AddTriangle(start,start+i+1,start+i+2);
        }
        private void Add(VertexHelper vh,Vector2 p)
        {
            var v=UIVertex.simpleVert;v.color=color;v.position=p;vh.AddVert(v);
        }
    }
}
