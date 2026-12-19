// Красный контур для врага под прицелом (см. T26Health.SetHighlight).
// Рисует раздутую копию детали, видимую только изнутри (Cull Front), - получается обводка по силуэту.
Shader "Hidden/T26Outline"
{
    Properties { _Color ("Color", Color) = (1, 0.1, 0.08, 1) }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+10" }
        Pass
        {
            Cull Front
            ZWrite On
            ZTest LEqual

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; };
            struct v2f { float4 pos : SV_POSITION; };

            v2f vert (appdata v)
            {
                v2f o;
                float3 wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                float3 wn = normalize(mul(v.normal, (float3x3)unity_WorldToObject));
                float dist = distance(_WorldSpaceCameraPos, wp);
                // толщина контура примерно постоянна в пикселях (и при приближении прицелом тоже)
                float w = max(0.02, dist * 0.005 / unity_CameraProjection._m11);
                wp += wn * w;
                o.pos = mul(UNITY_MATRIX_VP, float4(wp, 1.0));
                return o;
            }

            fixed4 frag (v2f i) : SV_Target { return _Color; }
            ENDCG
        }
    }
}
