Shader "ToyRoom/Pajamas"
{
    Properties
    {
        _MainTex ("Player", 2D) = "white" {}
        _BumpMap ("Normals", 2D) = "bump" {}
        _Cloth ("Cloth", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Lambert
        sampler2D _MainTex;
        sampler2D _BumpMap;
        fixed4 _Cloth;
        struct Input { float2 uv_MainTex; };

        void surf(Input IN, inout SurfaceOutput o)
        {
            fixed3 baseColor = tex2D(_MainTex, IN.uv_MainTex).rgb;
            // PlayerDiffuse 的布料偏蓝，肤色偏红，保留皮肤及原有明暗。
            half fabric = 1 - smoothstep(0.01, 0.14, baseColor.r - baseColor.b);
            o.Albedo = lerp(baseColor, baseColor.b * _Cloth.rgb, fabric);
            o.Normal = UnpackNormal(tex2D(_BumpMap, IN.uv_MainTex));
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
