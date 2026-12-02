using System;
using System.Collections.Generic;
using UnityEngine;

namespace ReturnToHome
{
    public sealed partial class ExcavationPlanet : MonoBehaviour
    {
        [SerializeField] Transform terrain, growth;
        [SerializeField] SurveyRules rules;
        public SurveyRules Rules => rules;
        public double InitialVolume {get; private set;}
        public int Unfinished {get; private set;}
        public int Revision {get; private set;}
        const int W=PlanetPatch.Width;
        sealed class Column
        {
            public int id;
            public Vector3 up;
            public Vector3Int key;
            public float radius;
            public double area, radialScale=1;
            public int surface;
            public Color32 paint;
            public readonly double[] volume=new double[4];
            public readonly List<Tile> tiles=new(2);
        }
        sealed class Tile
        {
            public readonly List<(Transform prop,float ground)> props=new();
            public MeshFilter filter;
            public MeshCollider collider;
            public Mesh mesh;
            public Column[] columns=new Column[W*W];
            public readonly List<Column> samples=new(W*W);
            public readonly Dictionary<Column,int> indices=new(W*W);
            public readonly List<Vector3> points=new(W*W);
            public readonly List<Color32> colors=new(W*W);
            public readonly List<int> faces=new(PlanetPatch.Side*PlanetPatch.Side*6);
            public bool topologyDirty=true;
            public Triangle[] roots;
            public Vector3 axis;
            public float angularSpan;
        }
        readonly List<Tile> tiles=new();
        readonly List<Column> all=new();
        readonly HashSet<Tile> dirty=new();
        readonly List<Tile> pending=new();
        readonly Dictionary<Vector3Int,Tile> patchAt=new();
        readonly HashSet<Column> touched=new();
        int cursor;
        static double Cube(double v)=>v*v*v;

        void Awake()
        {
            var grid=new Dictionary<Vector3Int,Column>();
            foreach(var patch in terrain.GetComponentsInChildren<PlanetPatch>())
            {
                var t=new Tile {filter=patch.GetComponent<MeshFilter>(),collider=patch.GetComponent<MeshCollider>()};
                var points=t.filter.sharedMesh.vertices;
                var colors=t.filter.sharedMesh.colors32;
                t.axis=points[W*W/2].normalized;
                patchAt.Add(new Vector3Int(patch.face,patch.x,patch.y),t);
                for(int j=0;j<W;j++)
                for(int i=0;i<W;i++)
                {
                    int k=j*W+i;
                    var key=PlanetPatch.Key(patch.face,patch.x*PlanetPatch.Side+i,patch.y*PlanetPatch.Side+j)*FineSteps;
                    if(!grid.TryGetValue(key,out var col))
                    {
                        col=new Column {id=all.Count,key=key,up=points[k].normalized,radius=points[k].magnitude,paint=colors[k]};
                        grid.Add(key,col); all.Add(col);
                    }
                    Attach(t,col); t.columns[k]=col;
                    t.angularSpan=Mathf.Max(t.angularSpan,(col.up-t.axis).magnitude);
                }
                for(int j=0;j<W-1;j++)
                for(int i=0;i<W-1;i++)
                {
                    int k=j*W+i;
                    AddArea(t.columns[k],t.columns[k+1],t.columns[k+W+1]);
                    AddArea(t.columns[k],t.columns[k+W+1],t.columns[k+W]);
                }
                tiles.Add(t);
            }
            foreach(var col in all)
            {
                double top=col.radius;
                for(int layer=0;layer<4;layer++)
                {
                    double bottom=rules.LayerBottom(layer,col.radius);
                    col.volume[layer]=(Cube(top)-Cube(bottom))*col.area/3;
                    InitialVolume+=col.volume[layer]; top=bottom;
                }
            }
            Unfinished=all.Count;
            foreach(Transform prop in growth)
            {
                var tile=Locate(prop.localPosition,out _,out _,out _);
                tile.props.Add((prop,(Surface(prop.position)-transform.position).magnitude));
            }
        }

        public bool IsTerrain(Collider c)=>c && c.transform.IsChildOf(terrain);
        public int LayerAt(Vector3 world)=>Nearest(world-transform.position).surface;
        public bool ClearForDeck(Vector3 center,float halfWidth)
        {
            var p=center-transform.position;
            float edge=halfWidth+3;
            foreach(var c in all)
            {
                if(c.up.y<.95f) continue;
                var v=c.up*c.radius;
                // Include border triangles when checking the space occupied by the new deck.
                if(Mathf.Abs(v.x-p.x)<edge && Mathf.Abs(v.z-p.z)<edge && v.y>p.y-.45f) return false;
            }
            return true;
        }
        public bool WorkPoint(Vector3 nearby,float distance,int maxLayer,out Vector3 world)
        {
            var origin=nearby-transform.position;
            Column best=null;
            float bestDistance=float.MaxValue;
            // A local pass on the shell keeps ground robots close to their last cut.
            foreach(var t in tiles)
            {
                if((t.axis-origin.normalized).magnitude>t.angularSpan+distance/Mathf.Max(20,origin.magnitude)) continue;
                foreach(var col in t.samples)
                {
                    if(col.surface>maxLayer) continue;
                    float d=(col.up*col.radius-origin).sqrMagnitude;
                    if(d<bestDistance && d<=distance*distance) { best=col; bestDistance=d; }
                }
            }
            if(best==null)
            {
                cursor=(cursor+7919)%all.Count;
                for(int i=0;i<all.Count;i++)
                {
                    if(all[cursor].surface<=maxLayer) { best=all[cursor]; break; }
                    cursor=(cursor+1)%all.Count;
                }
            }
            world=best==null?nearby:transform.position+best.up*best.radius;
            return best!=null;
        }

        public double Cut(Vector3 world,float brush,float depth,int deepest,MineralLoad output,double budget=double.MaxValue,
            Plane? frontLimit=null)
        {
            if(budget<=0 || depth<=0 || brush<=0) return 0;
            Vector3 local=world-transform.position;
            float radius=local.magnitude;
            Vector3 axis=local.normalized;
            float chord=Mathf.Min(2,brush/Mathf.Max(rules.coreRadius,radius));
            double mined=0;
            // Refine the entire footprint before mining, including both sides of patch borders.
            if(brush<6) RefineFootprint(axis,radius,brush);
            touched.Clear();
            foreach(var t in tiles)
            {
                if((t.axis-axis).sqrMagnitude>(chord+t.angularSpan)*(chord+t.angularSpan)) continue;
                foreach(var c in t.samples)
                {
                    float d=(c.up-axis).sqrMagnitude/(chord*chord);
                    if(d>=1 || c.surface>deepest || !touched.Add(c)) continue;
                    if(frontLimit.HasValue && !frontLimit.Value.GetSide(transform.position+c.up*c.radius)) continue;
                    // A side cut can remove buried material. Overburden settles radially with its identity intact.
                    double top=c.radius;
                    double effectiveArea=c.area/c.radialScale;
                    double work=depth*(1-d);
                    bool changed=false;
                    for(int k=c.surface;k<=deepest && k<4 && work>0 && mined<budget;k++)
                    {
                        if(c.volume[k]<=0) continue;
                        double bottom=Math.Cbrt(Math.Max(Cube(rules.coreRadius),Cube(top)-3*c.volume[k]/effectiveArea));
                        if(radius+brush<bottom) { top=bottom; continue; }
                        if(radius-brush>top) break;
                        double thickness=work/rules.density[k];
                        double amount=Math.Min(c.volume[k],Math.Min(budget-mined,(Cube(top)-Cube(Math.Max(bottom,top-thickness)))*effectiveArea/3));
                        if(thickness>=top-bottom-.0001 && budget-mined>=c.volume[k]) amount=c.volume[k];
                        if(amount<=0) break;
                        c.volume[k]-=amount; output.mass[k]+=amount; mined+=amount;
                        work-=Math.Max(0,top-Math.Cbrt(Math.Max(0,Cube(top)-3*amount/effectiveArea)))*rules.density[k];
                        top=bottom; changed=true;
                    }
                    if(!changed) continue;
                    while(c.surface<4 && c.volume[c.surface]<=0) c.surface++;
                    if(c.surface==4) Unfinished--;
                    double remaining=c.volume[0]+c.volume[1]+c.volume[2]+c.volume[3];
                    c.radius=(float)Math.Cbrt(Cube(rules.coreRadius)+3*remaining/effectiveArea);
                    foreach(var owner in c.tiles) Mark(owner);
                }
            }
            return mined;
        }
        void LateUpdate()
        {
            if(pending.Count>0) Revision++;
            foreach(var t in pending)
            {
                if(!t.mesh) { t.mesh=Instantiate(t.filter.sharedMesh); t.mesh.MarkDynamic(); t.filter.sharedMesh=t.mesh; }
                t.points.Clear(); t.colors.Clear();
                foreach(var c in t.samples)
                {
                    t.points.Add(c.up*c.radius);
                    t.colors.Add(c.surface==0?c.paint:(Color32)Color.Lerp(SurveyRules.Stone[c.surface],c.paint,.13f));
                }
                t.collider.sharedMesh=null;
                t.mesh.SetVertices(t.points); t.mesh.SetColors(t.colors);
                if(t.topologyDirty)
                {
                    t.faces.Clear();
                    for(int index=0;index<2*(W-1)*(W-1);index++)
                    {
                        if(t.roots!=null) WriteTriangle(t,t.roots[index]);
                        else { Corners(t,index,out var a,out var b,out var c); WriteLeaf(t,a,b,c); }
                    }
                    if(t.samples.Count>65535) t.mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
                    t.mesh.SetTriangles(t.faces,0,false); t.topologyDirty=false;
                }
                t.mesh.RecalculateBounds(); t.mesh.RecalculateNormals();
                t.collider.sharedMesh=t.mesh;
                for(int i=t.props.Count-1;i>=0;i--)
                {
                    var (prop,ground)=t.props[i];
                    if(ground-(Surface(prop.position)-transform.position).magnitude<=.45f) continue;
                    prop.gameObject.SetActive(false); t.props.RemoveAt(i);
                }
            }
            pending.Clear(); dirty.Clear();
        }
        void OnDestroy() { foreach(var t in tiles) if(t.mesh) Destroy(t.mesh); }
    }
}
