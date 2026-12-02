using UnityEngine;


namespace ReturnToHome
{
    public static class RegolithField
    {
        public const float Radius = 368.64f;
        public const float CampFlatRadius = 44;
        public const float CampTransitionRadius = 66;
        static readonly (Vector3 center, float radius)[] Craters = {
            (new Vector3(53,Radius,-57).normalized * Radius, 23f),
            (new Vector3(-79,Radius,29).normalized * Radius, 32f),
            (new Vector3(.61f,.24f,-.76f).normalized * Radius, 44f),
            (new Vector3(.64f,.16f,-.75f).normalized * Radius, 17f),
            (new Vector3(-.82f,-.44f,.37f).normalized * Radius, 36f),
            (new Vector3(.20f,-.83f,.53f).normalized * Radius, 54f),
            (new Vector3(-.43f,.49f,.76f).normalized * Radius, 27f)
        };

        static float Noise(Vector3 p) =>
            (Mathf.PerlinNoise(p.x+31.1f,p.y+9.7f) + Mathf.PerlinNoise(p.y+19.3f,p.z+41.8f)
            + Mathf.PerlinNoise(p.z+53.4f,p.x+13.6f)) / 3;

        static float Mound(float x, float z, float width, float depth)
        {
            x /= width;
            z /= depth;
            return Mathf.Exp(-x*x-z*z);
        }

        static float CraterRelief(Vector3 p)
        {
            float height = 0;
            foreach (var crater in Craters)
            {
                float distanceSq = (p - crater.center).sqrMagnitude;
                if (distanceSq > 2.25f * crater.radius * crater.radius) continue;
                float erosion = Noise(p * .083f) - .5f;
                float t = Mathf.Sqrt(distanceSq) / crater.radius * (1 + .13f * erosion);
                float bowl = 1 - Mathf.SmoothStep(0,1,Mathf.InverseLerp(.22f,1,t));
                float rim = (t - 1) / .21f;
                height += crater.radius * ((.13f + .07f * erosion) * Mathf.Exp(-rim * rim) - .24f * bowl);
            }
            return height;
        }

        public static float SurfaceRadius(Vector3 n)
        {
            Vector3 p = n * Radius;
            float land = Noise(p * .013f);
            float ridge = 1 - Mathf.Abs(Mathf.Sin(p.x*.027f + p.z*.018f + land*6));
            float height = (land-.49f)*32 + ridge*ridge*6 + (Noise(p*.055f)-.5f)*4 + CraterRelief(p);
            if (n.y < .88f) return Radius + height;
            float distance = new Vector2(p.x,p.z).magnitude;
            // A level clearing, a low saddle to the east, and two distinct ridges behind the camp.
            height += 28*Mound(p.x+66,p.z+68+.36f*p.x,34,19) + 21*Mound(p.x-55,p.z+105-.31f*p.x,27,18)
                    + 19*Mound(p.x+85,p.z-65,24,35) - 5*Mound(p.x-38,p.z-52,27,25);
            if (distance >= CampTransitionRadius) return Radius + height;
            float blend = Mathf.SmoothStep(0,1,Mathf.InverseLerp(CampFlatRadius,CampTransitionRadius,distance));
            return Mathf.Lerp(Radius / n.y,Radius + height,blend);
        }

        public static Color32 Paint(Vector3 p)
        {
            float altitude = p.magnitude - Radius;
            float drift = .5f + .26f * Mathf.Sin(.077f*p.x+.035f*p.y+.041f*p.z)
                              + .16f * Mathf.Sin(.031f*p.z-.025f*p.x+.022f*p.y)
                              + .07f * Mathf.Sin(.143f*p.y+.083f*p.z-.052f*p.x);
            Color dust = Color.Lerp(new Color(.64f,.39f,.29f),new Color(.85f,.65f,.47f),drift);
            Color basalt = Color.Lerp(new Color(.32f,.28f,.32f),new Color(.57f,.44f,.42f),drift);
            float ridge = Mathf.InverseLerp(4,22,altitude+(drift-.5f)*15);
            float bedrock = 1-Mathf.InverseLerp(-16,-5,altitude);
            return Color.Lerp(dust,basalt,Mathf.SmoothStep(0,1,Mathf.Max(ridge,bedrock)));
        }

    }
}
