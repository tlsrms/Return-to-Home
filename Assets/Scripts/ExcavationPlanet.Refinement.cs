using System;
using System.Collections.Generic;
using UnityEngine;

namespace ReturnToHome
{
    public sealed partial class ExcavationPlanet
    {
        const int FineSteps=16;
        const int MaxSplits=4;
        readonly Dictionary<(int,int),Column> midpoints=new();

        sealed class Triangle
        {
            public readonly Column a,b,c;
            public readonly double area;
            public readonly float span;
            public Triangle[] children;

            public Triangle(Column a,Column b,Column c,double area)
            {
                this.a=a; this.b=b; this.c=c; this.area=area;
                span=Mathf.Max((a.up-b.up).magnitude,Mathf.Max((b.up-c.up).magnitude,(c.up-a.up).magnitude));
            }
        }

        static double Area(Column a,Column b,Column c)=>.5*Vector3.Cross(b.up-a.up,c.up-a.up).magnitude;

        static void AddArea(Column a,Column b,Column c)
        {
            double share=Area(a,b,c)/3;
            a.area+=share; b.area+=share; c.area+=share;
        }

        static void Corners(Tile tile,int index,out Column a,out Column b,out Column c)
        {
            int cell=index/2;
            int start=cell/(W-1)*W+cell%(W-1);
            a=tile.columns[start];
            b=tile.columns[start+((index&1)==0?1:W+1)];
            c=tile.columns[start+((index&1)==0?W+1:W)];
        }

        static void Attach(Tile tile,Column column)
        {
            if(tile.indices.ContainsKey(column)) return;
            tile.indices.Add(column,tile.samples.Count);
            tile.samples.Add(column);
            column.tiles.Add(tile);
        }

        void Mark(Tile tile)
        {
            if(dirty.Add(tile)) pending.Add(tile);
        }

        void RefineFootprint(Vector3 axis,float radius,float brush)
        {
            float target=Mathf.Max(.32f,brush*.36f);
            float reach=(brush+target*2)/Mathf.Max(rules.coreRadius,radius);
            foreach(var tile in tiles)
            {
                if((tile.axis-axis).sqrMagnitude>(reach+tile.angularSpan)*(reach+tile.angularSpan)) continue;
                if(tile.roots==null)
                {
                    tile.roots=new Triangle[2*(W-1)*(W-1)];
                    for(int index=0;index<tile.roots.Length;index++)
                    {
                        Corners(tile,index,out var a,out var b,out var c);
                        tile.roots[index]=new Triangle(a,b,c,Area(a,b,c));
                    }
                }
                foreach(var root in tile.roots) Refine(root,axis,radius,reach,target,0);
            }
        }

        void Refine(Triangle tri,Vector3 axis,float radius,float reach,float target,int level)
        {
            if(level==MaxSplits || tri.span*radius<=target) return;
            if((tri.a.up-axis).sqrMagnitude>(reach+tri.span)*(reach+tri.span)) return;
            if(tri.children==null)
            {
                double share=tri.area/8;
                var ab=SplitEdge(tri.a,tri.b,share);
                var bc=SplitEdge(tri.b,tri.c,share);
                var ca=SplitEdge(tri.c,tri.a,share);
                double area=tri.area/4;
                tri.children=new[]{new Triangle(tri.a,ab,ca,area),new Triangle(ab,tri.b,bc,area),
                    new Triangle(ca,bc,tri.c,area),new Triangle(ab,bc,ca,area)};
            }
            foreach(var child in tri.children) Refine(child,axis,radius,reach,target,level+1);
        }

        static (int,int) Edge(Column a,Column b)=>a.id<b.id?(a.id,b.id):(b.id,a.id);

        Column SplitEdge(Column a,Column b,double share)
        {
            var edge=Edge(a,b);
            if(!midpoints.TryGetValue(edge,out var mid))
            {
                var key=(a.key+b.key)/2;
                mid=new Column {id=all.Count,key=key,up=((Vector3)key).normalized,
                    surface=4,radius=rules.coreRadius,paint=Color32.Lerp(a.paint,b.paint,.5f)};
                all.Add(mid);
                midpoints.Add(edge,mid);
            }
            foreach(var owner in a.tiles)
            {
                if(!b.tiles.Contains(owner)) continue;
                Attach(owner,mid); owner.topologyDirty=true; Mark(owner);
            }

            bool wasEmpty=mid.surface==4;
            // The new point starts on the old edge, even across an already excavated wall.
            double radius=wasEmpty?((Vector3)(a.key+b.key)).magnitude/
                (((Vector3)a.key).magnitude/(double)a.radius+((Vector3)b.key).magnitude/(double)b.radius):mid.radius;
            TransferShare(a,mid,share); TransferShare(b,mid,share);
            double volume=0;
            mid.surface=4;
            for(int i=3;i>=0;i--)
            {
                volume+=mid.volume[i];
                if(mid.volume[i]>0) mid.surface=i;
            }
            if(volume>0)
            {
                double depth=CubedShell(radius);
                mid.radialScale=depth>0?depth*mid.area/(3*volume):1;
                mid.radius=depth>0?(float)radius:(float)Math.Pow(Cube(rules.coreRadius)+3*volume/mid.area,1d/3);
                if(wasEmpty) Unfinished++;
            }
            return mid;
        }

        double CubedShell(double radius)=>Cube(radius)-Cube(rules.coreRadius);

        static void TransferShare(Column source,Column target,double area)
        {
            // Each child inherits a fraction of each geological layer, including previous cuts.
            double fraction=area/source.area;
            for(int k=0;k<4;k++)
            {
                double moved=source.volume[k]*fraction;
                source.volume[k]-=moved; target.volume[k]+=moved;
            }
            source.area-=area; target.area+=area;
        }

        void WriteTriangle(Tile tile,Triangle triangle)
        {
            if(triangle.children==null) WriteLeaf(tile,triangle.a,triangle.b,triangle.c);
            else foreach(var child in triangle.children) WriteTriangle(tile,child);
        }

        // A coarse neighbour uses the same edge points as the fine triangle across from it.
        bool StitchedEdge(ref Column a,ref Column b,ref Column c,out Column mid)
        {
            if(midpoints.TryGetValue(Edge(a,b),out mid)) return true;
            if(midpoints.TryGetValue(Edge(b,c),out mid)) { (a,b,c)=(b,c,a); return true; }
            if(midpoints.TryGetValue(Edge(c,a),out mid)) { (a,b,c)=(c,a,b); return true; }
            return false;
        }

        void WriteLeaf(Tile tile,Column a,Column b,Column c)
        {
            if(StitchedEdge(ref a,ref b,ref c,out var mid))
            {
                WriteLeaf(tile,a,mid,c); WriteLeaf(tile,mid,b,c);
                return;
            }
            tile.faces.Add(tile.indices[a]); tile.faces.Add(tile.indices[b]); tile.faces.Add(tile.indices[c]);
        }

        static bool Within(Column a,Column b,Column c,Vector3 point,Vector3 normal)
        {
            bool Left(Column p,Column q)=>Vector3.Dot(Vector3.Cross(q.key-p.key,point-(Vector3)p.key),normal)>=-.012f;
            return Left(a,b) && Left(b,c) && Left(c,a);
        }

        Tile Locate(Vector3 d,out int index,out Vector3 projected,out Vector3 normal)
        {
            if(d.sqrMagnitude<.000001f) d=Vector3.up;
            var abs=new Vector3(Mathf.Abs(d.x),Mathf.Abs(d.y),Mathf.Abs(d.z));
            float m=Mathf.Max(abs.x,Mathf.Max(abs.y,abs.z));
            int face=m==abs.x?(d.x>=0?0:1):m==abs.y?(d.y>=0?2:3):(d.z>=0?4:5);
            float u=face switch {0=>d.y,1=>-d.y,2=>d.z,3=>-d.z,4=>d.x,_=>-d.x};
            float v=face<2?d.z:face<4?d.x:d.y;
            int n=PlanetPatch.Resolution, side=PlanetPatch.Side;
            float x=(u/m+1)*(.5f*n),y=(v/m+1)*(.5f*n);
            int i=Mathf.Clamp((int)x,0,n-1),j=Mathf.Clamp((int)y,0,n-1);
            var tile=patchAt[new Vector3Int(face,i/side,j/side)];
            index=2*((j%side)*side+i%side)+(x-i>=y-j?0:1);
            projected=d/m*(n*FineSteps);
            normal=face switch {0=>Vector3.right,1=>Vector3.left,2=>Vector3.up,3=>Vector3.down,4=>Vector3.forward,_=>Vector3.back};
            return tile;
        }

        void Facet(Vector3 d,out Column a,out Column b,out Column c)
        {
            var tile=Locate(d,out int index,out var projected,out var normal);
            var tri=tile.roots?[index];
            while(tri?.children!=null)
            {
                var children=tri.children;
                tri=children[3];
                for(int k=0;k<3;k++)
                {
                    var child=children[k];
                    if(Within(child.a,child.b,child.c,projected,normal)) { tri=child; break; }
                }
            }
            if(tri!=null) { a=tri.a; b=tri.b; c=tri.c; }
            else Corners(tile,index,out a,out b,out c);
            while(StitchedEdge(ref a,ref b,ref c,out var mid))
            {
                if(Within(a,mid,c,projected,normal)) b=mid; else a=mid;
            }
        }

        Column Nearest(Vector3 direction)
        {
            Vector3 d=direction.normalized;
            Facet(d,out var a,out var b,out var c);
            var near=(a.up-d).sqrMagnitude<(b.up-d).sqrMagnitude?a:b;
            return (c.up-d).sqrMagnitude<(near.up-d).sqrMagnitude?c:near;
        }

        public Vector3 Surface(Vector3 world)
        {
            var d=(world-transform.position).normalized;
            if(d.sqrMagnitude<.5f) d=Vector3.up;
            Facet(d,out var a,out var b,out var c);
            Vector3 first=a.up*a.radius;
            var normal=Vector3.Cross(b.up*b.radius-first,c.up*c.radius-first);
            return transform.position+d*(Vector3.Dot(normal,first)/Vector3.Dot(normal,d));
        }
    }
}
