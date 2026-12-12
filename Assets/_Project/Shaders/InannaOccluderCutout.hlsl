#ifndef INANNA_OCCLUDER_CUTOUT_INCLUDED
#define INANNA_OCCLUDER_CUTOUT_INCLUDED

// Recorte circular com dither ao redor da Inanna, só no que está entre ela e a câmera.
// _InannaCutoutTarget: xyz = centro do corpo da Inanna no mundo, w = intensidade (0..1).
// _InannaCutoutParams: x = raio em metros na distância dela, y = suavidade da borda,
//                      z = folga de profundidade, w = altura mínima (mundo) do que pode ser recortado.
float4 _InannaCutoutTarget;
float4 _InannaCutoutParams;

static const float InannaBayer[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };

void InannaCutoutClip(float4 positionCS)
{
    float strength = _InannaCutoutTarget.w;
    if (strength <= 0.001) return;

    float2 uv = GetNormalizedScreenSpaceUV(positionCS);
    float3 positionWS = ComputeWorldSpacePosition(uv, positionCS.z, UNITY_MATRIX_I_VP);
    if (positionWS.y < _InannaCutoutParams.w) return;

    float3 fragView = TransformWorldToView(positionWS);
    float3 targetView = TransformWorldToView(_InannaCutoutTarget.xyz);
    float fragDepth = max(-fragView.z, 0.01);
    float targetDepth = max(-targetView.z, 0.01);
    if (fragDepth >= targetDepth - _InannaCutoutParams.z) return;

    float2 delta = fragView.xy / fragDepth - targetView.xy / targetDepth;
    float radius = _InannaCutoutParams.x / targetDepth * strength;
    float soft = saturate(_InannaCutoutParams.y);
    float outside = saturate((length(delta) - radius * (1.0 - soft)) / max(radius * soft, 1e-4));

    uint2 pixel = uint2(positionCS.xy) & 3;
    float threshold = (InannaBayer[pixel.y * 4 + pixel.x] + 0.5) / 16.0;
    clip(outside - threshold);
}

#endif
