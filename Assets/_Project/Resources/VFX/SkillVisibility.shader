Shader "Necrocis/SkillVisibility"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Style ("Cleave, spear or virus", Float) = 0
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
        [PerRendererData] _AlphaTex ("External Alpha", 2D) = "white" {}
        [PerRendererData] _EnableExternalAlpha ("Enable External Alpha", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="False" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex SpriteVert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ ETC1_EXTERNAL_ALPHA
            #include "UnitySprites.cginc"

            half _Style;
            fixed4 Frag(v2f input) : SV_Target
            {
                float2 uv = input.texcoord;
                if (_Style < 0.5)
                {
                    // Preserve the pale cutting edge while opening the dark inner web.
                    fixed4 blade = SampleSpriteTexture(uv);
                    half edge = max(smoothstep(0.035, 0.55, blade.g),
                                    0.86 * smoothstep(0.25, 0.86, blade.r));
                    half reach = smoothstep(0.12, 0.42, length(uv - 0.5));
                    blade.a *= lerp(0.16 + reach * 0.28, 1.0, edge);
                    return blade * input.color;
                }
                if (_Style < 1.5)
                {
                    // Sample a narrow band along the original axis. Keep the head at its authored X.
                    uv.y = (uv.y - 0.5) * 2.15 + 0.5;
                    clip(min(uv.y, 1.0 - uv.y));
                    fixed4 spear = SampleSpriteTexture(uv);
                    spear.a *= lerp(0.04, 0.86, smoothstep(0.20, 0.85, uv.x));
                    return spear * input.color;
                }
                // Keep the animated boundary when several poison detonations overlap.
                fixed4 virus = SampleSpriteTexture(uv);
                virus.a *= 0.12 + 0.40 * smoothstep(0.10, 0.40, length(uv - 0.5));
                return virus * input.color;
            }
            ENDCG
        }
    }
}
