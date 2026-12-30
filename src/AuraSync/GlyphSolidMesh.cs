using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace AuraSync
{
    // Tessellate the actual shaped WPF glyph outlines. A sweep between vertex
    // heights builds front/back caps, including counters (holes). Side quads
    // give each glyph real thickness. Geometry is rebuilt only for new text/layout.
    internal static class GlyphSolidMesh
    {
        internal const int EdgeBudget=2400, TriangleBudget=42000;
        internal sealed class Result
        {
            internal MeshGeometry3D Caps {get;}
            internal MeshGeometry3D Walls {get;}
            internal Rect Bounds {get;}
            internal Result(MeshGeometry3D caps,MeshGeometry3D walls,Rect bounds)
            {Caps=caps;Walls=walls;Bounds=bounds;}
        }
        private readonly struct Edge
        {
            internal readonly Point A,B;
            internal double Top=>Math.Min(A.Y,B.Y);
            internal double Bottom=>Math.Max(A.Y,B.Y);
            internal Edge(Point a,Point b){A=a;B=b;}
            internal double X(double y)=>A.X+(B.X-A.X)*(y-A.Y)/(B.Y-A.Y);
        }
        private sealed class MeshWriter
        {
            internal readonly MeshGeometry3D Mesh=new(){Positions=new Point3DCollection(),TriangleIndices=new Int32Collection(),Normals=new Vector3DCollection()};
            internal int Count=>Mesh.TriangleIndices.Count/3;
            internal void Tri(Point3D a,Point3D b,Point3D c)
            {
                Vector3D normal=Vector3D.CrossProduct(b-a,c-a);
                if(normal.LengthSquared<1e-15)return;
                normal.Normalize();
                int k=Mesh.Positions.Count;
                Mesh.Positions.Add(a);Mesh.Positions.Add(b);Mesh.Positions.Add(c);
                Mesh.Normals.Add(normal);Mesh.Normals.Add(normal);Mesh.Normals.Add(normal);
                Mesh.TriangleIndices.Add(k);Mesh.TriangleIndices.Add(k+1);Mesh.TriangleIndices.Add(k+2);
            }
            internal void Quad(Point3D a,Point3D b,Point3D c,Point3D d)
            {Tri(a,b,c);Tri(a,c,d);}
        }
        internal static Result? Build(Geometry ink,double unit,double thickness)
        {
            Rect bounds=ink.Bounds;
            if(bounds.IsEmpty||bounds.Width<.1||bounds.Height<.1||!double.IsFinite(bounds.Width)||!double.IsFinite(bounds.Height))return null;
            // Outline the filled region first: removes overlaps and normalizes
            // winding before even-odd scan conversion. The flatten tolerance is
            // subpixel at the requested font size.
            PathGeometry path=ink.GetOutlinedPathGeometry(.38,ToleranceType.Absolute)
                .GetFlattenedPathGeometry(.38,ToleranceType.Absolute);
            var edges=new List<Edge>();
            var contours=new List<List<Edge>>();
            foreach(PathFigure figure in path.Figures)
            {
                if(!figure.IsFilled)continue;
                var contour=new List<Edge>();
                Point start=figure.StartPoint,last=start;
                void Add(Point p)
                {
                    if((p-last).LengthSquared>1e-10){var edge=new Edge(last,p);edges.Add(edge);contour.Add(edge);}
                    last=p;
                }
                foreach(PathSegment segment in figure.Segments)
                {
                    if(segment is PolyLineSegment poly){foreach(Point p in poly.Points)Add(p);}
                    else if(segment is LineSegment line)Add(line.Point);
                    else return null; // Flattening should have removed all curves.
                    if(edges.Count>EdgeBudget)return null;
                }
                Add(start);
                if(edges.Count>EdgeBudget)return null;
                if(contour.Count>=3)contours.Add(contour);
            }
            if(edges.Count<3)return null;
            double cx=bounds.Left+bounds.Width*.5,cy=bounds.Top+bounds.Height*.5;
            double z=Math.Clamp(thickness,.035,.55)*.5;
            Point3D P(double x,double y,double depth)=>new((x-cx)/unit,(cy-y)/unit,depth);
            var caps=new MeshWriter();var walls=new MeshWriter();
            foreach(Edge e in edges)
            {
                Point3D a=P(e.A.X,e.A.Y,z),b=P(e.B.X,e.B.Y,z);
                Point3D c=P(e.B.X,e.B.Y,-z),d=P(e.A.X,e.A.Y,-z);
                walls.Quad(a,b,c,d);
            }
            // Merge X-overlapping contour intervals (including nested holes).
            // Sweep each independent cluster, avoiding quadratic duplication of
            // scan rows across unrelated glyphs on a long lyric.
            var clusters=new List<List<Edge>>();
            var sorted=contours.Select(c=>new {Edges=c,Left=c.Min(e=>Math.Min(e.A.X,e.B.X)),
                Right=c.Max(e=>Math.Max(e.A.X,e.B.X))}).OrderBy(c=>c.Left);
            double right=double.NegativeInfinity;
            foreach(var item in sorted)
            {
                if(clusters.Count==0||item.Left>right+1e-7)
                {clusters.Add(new List<Edge>());right=item.Right;}
                else right=Math.Max(right,item.Right);
                clusters[^1].AddRange(item.Edges);
            }
            foreach(var cluster in clusters)
            {
                var sweep=cluster.Where(e=>e.Bottom-e.Top>1e-8).OrderBy(e=>e.Top).ToArray();
                var levels=sweep.SelectMany(e=>new[]{e.Top,e.Bottom}).Distinct().OrderBy(y=>y).ToArray();
                var active=new List<Edge>();int next=0;
                for(int k=0;k+1<levels.Length;k++)
                {
                    double y0=levels[k],y1=levels[k+1];
                    if(y1-y0<1e-8)continue;
                    double mid=(y0+y1)*.5;
                    active.RemoveAll(e=>e.Bottom<=mid);
                    while(next<sweep.Length&&sweep[next].Top<=mid)
                    {if(sweep[next].Bottom>mid)active.Add(sweep[next]);next++;}
                    active.Sort((a,b)=>a.X(mid).CompareTo(b.X(mid)));
                    // Filled boundaries cross an even number of times.
                    if((active.Count&1)!=0)return null;
                    for(int j=0;j<active.Count;j+=2)
                    {
                        Edge l=active[j],r=active[j+1];
                        if(r.X(mid)-l.X(mid)<1e-8)continue;
                        double lx0=l.X(y0),lx1=l.X(y1),rx0=r.X(y0),rx1=r.X(y1);
                        if(rx0<lx0-1e-5||rx1<lx1-1e-5)return null;
                        caps.Quad(P(lx0,y0,z),P(lx1,y1,z),P(rx1,y1,z),P(rx0,y0,z));
                        caps.Quad(P(rx0,y0,-z),P(rx1,y1,-z),P(lx1,y1,-z),P(lx0,y0,-z));
                        if(caps.Count+walls.Count>TriangleBudget)return null;
                    }
                }
            }
            if(caps.Count==0||walls.Count==0)return null;
            caps.Mesh.Freeze();walls.Mesh.Freeze();
            return new Result(caps.Mesh,walls.Mesh,bounds);
        }
    }
}
