namespace Cairn.Rfa.Interchange;

/// <summary>How to fix each finding of the glTF and OBJ mesh imports (<see cref="MeshImportIssue"/>), in plain words; empty when there is nothing to say.</summary>
public static class MeshImportFixes
{
    /// <summary>For a finding of <see cref="GltfMeshImport"/>.</summary>
    public static string ForGltf(string code) => code switch
    {
        "MI001" => "Fix: the engine animates at most 50 bones. Remove or merge helper bones in your 3D tool, or keep the skeleton of an existing mesh.",
        "MI002" => "Fix: rename it in your 3D tool to fit (bone and sphere names 23 characters, submeshes 23, textures 31, prop points 67), using plain Latin letters.",
        "MI003" => "Fix: keep at most three LODs (name the objects _LOD0, _LOD1, _LOD2) and delete or merge the rest.",
        "MI004" => "Fix: use at most 7 materials per LOD: merge materials, or bake them onto a shared texture.",
        "MI028" => "Fix: join the objects into one before exporting, or use the Merge fix of the mesh's problem V3C028 after importing.",
        "MI005" => "Nothing to fix: oversized batches are split automatically (fewer vertices per material draws faster).",
        "MI006" => "Fix: weight-paint those vertices in your 3D tool if they should follow another bone.",
        "MI007" => "Fix: limit the influences to 4 per vertex in your 3D tool (Blender: Weights › Limit Total) to choose what is dropped.",
        "MI008" => "Fix: only triangles are imported; convert or delete the point and line objects.",
        "MI009" => "Fix: export normals from your 3D tool if the smoothing looks wrong.",
        "MI010" => "Fix: unwrap the mesh (add a UV map) in your 3D tool; textures need UVs.",
        "MI011" => "Fix: rename the joint to the kept mesh's bone it stands for, or weight its vertices to a bone that exists.",
        "MI012" => string.Empty,
        "MI013" => "Fix: export the mesh objects too, not only the armature (Blender: include the visible or selected meshes).",
        "MI014" => "Check the LOD order; name the objects _LOD0, _LOD1, _LOD2 to control it.",
        "MI015" => "Fix: weight vertices only to deforming bones, or add those joints to the skin.",
        "MI016" => "Choose Character (.v3c) to keep the skin.",
        "MI017" => "Fix: add an armature and skin the mesh to it, or build a static mesh (.v3m).",
        "MI018" => "Fix: apply the transforms in your 3D tool and re-export; the bind pose was rebuilt from the node transforms.",
        "MI019" => "Usually harmless (stock meshes have such vertices); normalise the weights in your 3D tool if a vertex looks wrong.",
        "MI099" => "Fix: the message names the limit that was hit; change that in your 3D tool and import again.",
        _ => string.Empty,
    };

    /// <summary>For a finding of <see cref="ObjMeshImport"/>.</summary>
    public static string ForObj(string code) => code switch
    {
        "MI002" => "Fix: rename it in your 3D tool to fit (objects 23 characters, textures 31), using plain Latin letters. Long object names are shortened for you.",
        "MI009" => "Fix: export normals from your 3D tool (Blender: Geometry › Normals) if the shading looks wrong.",
        "MI010" => "Fix: unwrap the mesh (add a UV map) in your 3D tool and export UV coordinates; textures need them.",
        "MI012" => string.Empty,
        "MI013" => "Fix: export the mesh objects as faces (not only lines or points), or check that the right file was chosen.",
        "MI017" => "Fix: open the character mesh (.v3c) whose skeleton to use and tick “use its skeleton”, or build a static mesh (.v3m).",
        "MI020" => "Nothing to fix for a mesh: lines, points and curves are not geometry the game draws.",
        "MI021" => "Fix: keep the .mtl next to the .obj (same name as its mtllib line), or rename the materials after their textures.",
        "MI022" => "Check the texture names in the summary; set a diffuse image (map_Kd) on each material in your 3D tool to control them.",
        "MI023" => "Nothing to fix; triangulate in your 3D tool first if you want to control how polygons are split.",
        "MI024" => "Usually harmless; merge vertices by distance in your 3D tool to remove degenerate faces.",
        "MI025" => "Fix: for real skinning, weight-paint the mesh to the skeleton in your 3D tool and import it as glTF.",
        "MI026" => string.Empty,
        "MI027" => string.Empty,
        _ => ForGltf(code),
    };
}
