using UnityEngine;
using UnityEngine.UI;

namespace HeroHQ.Screens
{
    /// <summary>
    /// Lets a chain drawn as a tiled Image hang (B126): Unity draws a tiled picture as one small box per link, and this moves
    /// every corner down along a curve, most in the middle and nothing at the two ends.
    /// </summary>
    public sealed class ChainSag : BaseMeshEffect
    {
        float by;

        /// <summary>How far the middle hangs, in the chain's own px; 0 is a tight chain.</summary>
        public void Hang(float pixels)
        {
            if (by == pixels) return;
            by = pixels;
            graphic.SetVerticesDirty();
        }

        public override void ModifyMesh(VertexHelper mesh)
        {
            if (by == 0 || !IsActive()) return;
            var length = graphic.rectTransform.rect.width;
            var corner = new UIVertex();
            for (var i = 0; i < mesh.currentVertCount; i++)
            {
                mesh.PopulateUIVertex(ref corner, i);
                var along = corner.position.x / length;   // the chain's pivot is its hand end
                corner.position.y -= 4 * by * along * (1 - along);
                mesh.SetUIVertex(corner, i);
            }
        }
    }
}
