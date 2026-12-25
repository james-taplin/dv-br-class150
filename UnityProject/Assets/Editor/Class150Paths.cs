using System;
using System.IO;
using UnityEngine;

// Every folder outside the Unity project. Set CLASS150_GAME if the game is not in Steam's usual place.
public static class Class150Paths
{
    public static string Repository => Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));
    public static string Work => Environment.GetEnvironmentVariable("CLASS150_WORK") ?? Repository + "/build/work";
    public static string Game => (Environment.GetEnvironmentVariable("CLASS150_GAME") ?? "C:/Program Files (x86)/Steam/steamapps/common/Derail Valley").Replace('\\', '/').TrimEnd('/');
    public static string Managed => Game + "/DerailValley_Data/Managed";
    public static string Loader => Game + "/Mods/DVCustomCarLoader";
}
