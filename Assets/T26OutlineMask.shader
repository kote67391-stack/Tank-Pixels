// Невидимая "маска" танка под прицелом: помечает в stencil все пиксели, которые занимает танк.
// Контур (T26Outline) рисуется только там, где пометки нет, - то есть лишь вокруг общего силуэта.
Shader "Hidden/T26OutlineMask"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+10" }
        Pass
        {
            Cull Off
            ZWrite Off
            ZTest Always
            ColorMask 0
            Stencil { Ref 1 ReadMask 1 WriteMask 1 Comp Always Pass Replace }

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float4 vert (float4 vertex : POSITION) : SV_POSITION { return UnityObjectToClipPos(vertex); }
            fixed4 frag () : SV_Target { return 0; }
            ENDCG
        }
    }
}
