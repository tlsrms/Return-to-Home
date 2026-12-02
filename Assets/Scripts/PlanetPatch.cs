using UnityEngine;

namespace ReturnToHome
{
    // Matching integer directions weld cube faces and adjacent patch borders.
    public sealed class PlanetPatch : MonoBehaviour
    {
        public const int Resolution=160, Side=16, Width=Side+1;
        public int face, x, y;
        public static Vector3Int Key(int face,int u,int v)
        {
            int n=Resolution;
            int a=2*u-n, b=2*v-n;
            return face switch { 0=>new(n,a,b), 1=>new(-n,-a,b), 2=>new(b,n,a),
                3=>new(b,-n,-a), 4=>new(a,b,n), _=>new(-a,b,-n) };
        }
        public void Bake(Mesh mesh)
        {
            var points=new Vector3[Width*Width];
            var colors=new Color32[points.Length];
            var tris=new int[Side*Side*6];
            for(int j=0;j<Width;j++)
            for(int i=0;i<Width;i++)
            {
                int k=j*Width+i;
                Vector3 n=((Vector3)Key(face,x*Side+i,y*Side+j)).normalized;
                points[k]=n*RegolithField.SurfaceRadius(n);
                colors[k]=RegolithField.Paint(points[k]);
                if(i==Side || j==Side) continue;
                int t=(j*Side+i)*6;
                tris[t]=k; tris[t+1]=k+1; tris[t+2]=k+Width+1;
                tris[t+3]=k; tris[t+4]=k+Width+1; tris[t+5]=k+Width;
            }
            mesh.Clear();
            mesh.vertices=points; mesh.colors32=colors; mesh.triangles=tris;
            mesh.RecalculateNormals();
        }
    }
}
