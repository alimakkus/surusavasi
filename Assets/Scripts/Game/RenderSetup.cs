using UnityEngine;
using UnityEngine.Rendering;

namespace SuruSavasi.Game
{
    /// <summary>Oyun Unity'nin standart (Built-in) çizicisiyle çalışır. Projedeki URP varlıkları oyunda "different serialization layout"
    /// hatası verip dünyanın hiç çizilmemesine yol açıyordu (Windows ve Android'de). Oyun 2D sprite + IMGUI kullandığı için
    /// URP'ye ihtiyaç yok: açılışta çizim hattı standart çiziciye alınır. Proje ayarı geri yazılsa bile bu güvence kalır.</summary>
    public static class RenderSetup
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            if (QualitySettings.renderPipeline != null) QualitySettings.renderPipeline = null;
            if (GraphicsSettings.renderPipelineAsset != null) GraphicsSettings.renderPipelineAsset = null;
        }

        /// <summary>Sprite malzemesi: standart çizicide null (SpriteRenderer kendi varsayılanını kullanır).</summary>
        public static Material SpriteMaterial()
        {
            if (GraphicsSettings.currentRenderPipeline == null) return null;
            var sh = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default") ?? Shader.Find("Sprites/Default");
            return sh != null ? new Material(sh) : null;
        }
    }
}
