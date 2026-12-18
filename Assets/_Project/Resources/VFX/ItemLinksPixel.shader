Shader "Necrocis/ItemLinksPixel"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _PixelGrid ("Pixel Density", Float) = 24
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
            float _PixelGrid;
            half Mask(float2 uv)
            {
                if (any(uv < 0) || any(uv > 1)) return 0;
                return step(0.18, SampleSpriteTexture(uv).a);
            }
            fixed4 Frag(v2f input) : SV_Target
            {
                float grid = max(8, _PixelGrid);
                float2 uv = (floor(input.texcoord * grid) + 0.5) / grid;
                half center = Mask(uv);
                float2 stepX = float2(1.0 / grid, 0);
                float2 stepY = float2(0, 1.0 / grid);
                half edge = max(max(Mask(uv + stepX), Mask(uv - stepX)), max(Mask(uv + stepY), Mask(uv - stepY)));
                fixed3 ink = fixed3(0.20, 0.075, 0.16);
                fixed3 fill = SampleSpriteTexture(uv).rgb * input.color.rgb;
                return fixed4(lerp(ink, fill, center), max(center, edge) * input.color.a);
            }
            ENDCG
        }
    }
}
