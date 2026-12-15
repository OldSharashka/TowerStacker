#ifndef TOWER_PLANET_CURRENT_INCLUDED
#define TOWER_PLANET_CURRENT_INCLUDED

// Planet-local axis and turns per second. Positive longitude runs toward -along.
static const float3 CurrentAxis = normalize(float3(.36,.92,.14));
static const float CurrentDrift = .0056;
static const float CurrentRipple = .0077;
static const float CurrentFleck = .0086;

float3 CurrentSampleDirection(float3 p, float turns)
{
    float s, c;
    sincos(turns * (2.0 * PI), s, c);
    return p*c + cross(CurrentAxis,p)*s + CurrentAxis*dot(CurrentAxis,p)*(1-c);
}
#endif
