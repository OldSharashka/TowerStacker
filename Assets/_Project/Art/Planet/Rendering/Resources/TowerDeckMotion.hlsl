#ifndef TOWER_DECK_MOTION_INCLUDED
#define TOWER_DECK_MOTION_INCLUDED
// Cube coordinates agree at face seams. Fade into the last strip of a shared
// street, including connectors and the separate mesh that seals its underside.
float DeckWeight(float3 direction, float3 lo, float3 hi, float4 corners)
{
    float3 p = direction / max(abs(direction.x), max(abs(direction.y), abs(direction.z)));
    float3 gap = min(p-lo, hi-p);
    float weight = smoothstep(0,.095,min(gap.x,min(gap.y,gap.z)));
    if (corners.w > 0)
    {
        float3 local = p - corners.xyz;
        float a = abs(corners.x) > .9 ? local.y : local.x;
        float b = abs(corners.z) > .9 ? local.y : local.z;
        int quadrant = (a > 0 ? 1 : 0) + (b > 0 ? 2 : 0);
        if (((int)corners.w & (1 << quadrant)) != 0)
            weight *= 1 - smoothstep(.20,.31,min(abs(a),abs(b)));
    }
    return weight;
}

// The submerged skirt stays submerged. Only the exposed wall changes thickness.
// Above the cap the extra height of lanes, rails and crops is preserved.
float3 DeckTravel(float3 pos, float radius, float4 lo, float4 hi, float4 corners)
{
    float3 axis = normalize(pos);
    float height = clamp(length(pos)-radius, 0, radius * hi.w);
    return axis * (height * lo.w * DeckWeight(axis, lo.xyz, hi.xyz, corners));
}
#endif