using GrannyModding;
using UnityEngine;

namespace MyGrannyMod
{
    public class Mod : GrannyMod
    {
        public override void OnEnable() => Ctx.Log.Msg("hello");

        public override void OnGameStarted() => Hud.Message("Run!", 3f);

        public override void OnUpdate()
        {
            if (!Game.InHouse || !Player.IsAwake) return;
            if (Input.GetKeyDown(KeyCode.G)) Granny.GoTo(Player.Position);   // call her over
        }
    }
}
