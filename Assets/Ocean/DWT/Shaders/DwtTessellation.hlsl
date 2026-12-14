#ifndef GREAT_VOYAGE_DWT_TESSELLATION
#define GREAT_VOYAGE_DWT_TESSELLATION

// Resolve the instance transform in the control vertex stage. Hull/Domain
// then use world coordinates and never depend on a lost instance ID.
struct DwtControlPoint
{
    float3 world : INTERNALTESSPOS;
};
struct DwtPatchFactors
{
    float edge[3] : SV_TessFactor;
    float inside : SV_InsideTessFactor;
};

DwtControlPoint DwtControlVertex(DwtAttributes input)
{
    UNITY_SETUP_INSTANCE_ID(input);
    DwtControlPoint o;
    o.world=TransformObjectToWorld(input.positionOS.xyz);
    return o;
}

float DwtGeometrySpacing(float3 world)
{
    float distanceToCamera=distance(world,_DwtLodCamera.xyz);
    float blend=smoothstep(_DwtGeometryLod.x,_DwtGeometryLod.y,distanceToCamera);
    return lerp(_DwtGeometryLod.z,_DwtGeometryLod.w,blend);
}

float DwtEdgeFactor(float3 a,float3 b)
{
    // Both sides of a shared edge evaluate identical endpoints and midpoint.
    // No tile ID, tile quality tier or patch interior affects this result.
    float spacing=max(.01,DwtGeometrySpacing((a+b)*.5));
    return clamp(distance(a,b)/spacing,2,_DwtMaxTessellation);
}

DwtPatchFactors DwtPatchConstants(InputPatch<DwtControlPoint,3> patch)
{
    DwtPatchFactors o;
    o.edge[0]=DwtEdgeFactor(patch[1].world,patch[2].world);
    o.edge[1]=DwtEdgeFactor(patch[2].world,patch[0].world);
    o.edge[2]=DwtEdgeFactor(patch[0].world,patch[1].world);
    o.inside=max(o.edge[0],max(o.edge[1],o.edge[2]));
    return o;
}

[domain("tri")]
[partitioning("fractional_even")]
[outputtopology("triangle_cw")]
[outputcontrolpoints(3)]
[patchconstantfunc("DwtPatchConstants")]
DwtControlPoint DwtHull(InputPatch<DwtControlPoint,3> patch,uint id : SV_OutputControlPointID)
{
    return patch[id];
}

[domain("tri")]
DwtVaryings DwtDomain(DwtPatchFactors factors,OutputPatch<DwtControlPoint,3> patch,
    float3 barycentric : SV_DomainLocation)
{
    float3 world=patch[0].world*barycentric.x+patch[1].world*barycentric.y+patch[2].world*barycentric.z;
    // Filter width is a continuous world/camera function, rather than a
    // patch/tile constant that could displace the two sides differently.
    float spacing=max(_MeshSpacing,DwtGeometrySpacing(world));
    return DwtWorldVertex(world,float2(spacing,spacing));
}

#endif
