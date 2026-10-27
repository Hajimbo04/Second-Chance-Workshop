# Procedural dirt setup
1. Wait for Unity to import the scripts and shader.
2. Open your item prefab. Select the body object with Renderer, SurfaceCleaning and ItemHoverHandler.
3. Run Tools > Cleaning > Set Up Selected Objects. Save the prefab.
4. Enter Play Mode. The material instances are created at runtime, preserving the clean texture/tint.
5. Configure DefaultDirt.mat: Dirt Map (optional), Dirt Color, Noise Scale, Edge Softness and Outline Color/Width.
6. DirtyObject.startingDirtRange defaults to 0.3¨C1. Customer ItemData.startingDirtLevel takes precedence through SurfaceCleaning.
7. Existing scrubbing updates dirt = 1 - cleanProgress. Completion/state/audio behavior is unchanged.
8. Public APIs: SetDirtAmount(float), Clean(float), SetOutline(bool). ItemHoverHandler calls SetOutline using its camera raycast.
   SurfaceCleaning is authoritative while attached: external gameplay should also update cleanProgress/isClean if it changes cleaning completion.
9. Ghosts and internal components are not automatically included. Assign only the desired shell renderers in Target Renderers.
10. Outline is a Fresnel surface rim, not an expanded silhouette. Hard-edged cubes may highlight whole grazing faces.
11. Shader uses main-light diffuse + spherical-harmonic ambient, fog, shadow receiving/casting and depth.
    It is not a full URP Lit replacement: no metallic/specular response, additional lights, baked lightmaps, normal maps or SSAO depth-normals pass.
12. Dirty/clean materials on legacy objects continue working without DirtyObject.
13. Dirt amount is randomized once per instantiated object, not each enable. The existing SaveManager does not persist dirt.
14. New material instances are released on destruction. Assign the Dirt Material reference so shader inclusion does not rely on Shader.Find at runtime.
Validation: C# compiled against installed Unity/project assemblies. GPU shader compilation and Play Mode testing must be done in Unity; the setup menu checks ShaderUtil.ShaderHasError before configuring objects.
