using UnityEngine;

namespace Necrocis
{
    internal sealed class PlayerShieldVisual : MonoBehaviour
    {
        private static Mesh shell;
        private static readonly int Tint = Shader.PropertyToID("_Color");
        private MeshRenderer surface;
        private MaterialPropertyBlock properties;

        internal static PlayerShieldVisual Create(SpriteRenderer body)
        {
            var obj = new GameObject("PlayerShieldShell");
            obj.transform.SetParent(body.transform, false);
            var result = obj.AddComponent<PlayerShieldVisual>();
            if (shell == null) shell = BuildShell();
            obj.AddComponent<MeshFilter>().sharedMesh = shell;
            result.surface = obj.AddComponent<MeshRenderer>();
            result.surface.sharedMaterial = TextureSpriteCache.GetSpriteMaterial();
            result.surface.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            result.surface.receiveShadows = false;
            result.properties = new MaterialPropertyBlock();
            return result;
        }

        internal void Show(SpriteRenderer body, float fraction, float now)
        {
            if(transform.parent!=body.transform) transform.SetParent(body.transform,false);
            gameObject.layer=body.gameObject.layer;
            var bounds=body.sprite.bounds;
            transform.localPosition=new Vector3(body.flipX?-bounds.center.x:bounds.center.x,body.flipY?-bounds.center.y:bounds.center.y,0);
            float height=bounds.size.y*.65f;
            transform.localScale=new Vector3(Mathf.Max(bounds.size.x*.69f,height*.78f),height,1);
            surface.sortingLayerID=body.sortingLayerID;
            surface.sortingOrder=body.sortingOrder+1;
            // Shield HP has no timeout. Warn only while the remaining balance is at most half.
            float opacity = fraction > .5f ? 1f : .60f + .34f * Mathf.Cos(now * (2f*Mathf.PI*1.5f));
            properties.SetColor(Tint,new Color(1,1,1,opacity));
            surface.SetPropertyBlock(properties);
            surface.enabled=true;
        }

        internal void Hide() => surface.enabled=false;

        // Vertex alpha gives a transparent centre, a thin rim, and a soft upper glint.
        private static Mesh BuildShell()
        {
            const int sides=64;
            float[] radii={0,.70f,.91f,.963f,.98f,1f};
            float[] opacity={.025f,.055f,.13f,.26f,.73f,0};
            var vertices=new Vector3[1+(radii.Length-1)*sides];
            var colors=new Color[vertices.Length];
            var triangles=new int[sides*(3+(radii.Length-2)*6)];
            colors[0]=new Color(.17f,.55f,1f,opacity[0]);int at=0;
            for(int ring=1;ring<radii.Length;ring++)
            for(int i=0;i<sides;i++)
            {
                float a=i*2f*Mathf.PI/sides;var dir=new Vector2(Mathf.Cos(a),Mathf.Sin(a));
                int v=1+(ring-1)*sides+i, next=1+(ring-1)*sides+(i+1)%sides;
                vertices[v]=dir*radii[ring];
                float glint=Mathf.Clamp01(Vector2.Dot(dir,new Vector2(-.5f,.866f)));
                colors[v]=Color.Lerp(new Color(.12f,.46f,.97f),new Color(.65f,.88f,1f),glint*glint);
                colors[v].a=opacity[ring];
                if(ring==1){triangles[at++]=0;triangles[at++]=v;triangles[at++]=next;}
                else {triangles[at++]=v-sides;triangles[at++]=v;triangles[at++]=next;
                      triangles[at++]=v-sides;triangles[at++]=next;triangles[at++]=next-sides;}
            }
            var mesh=new Mesh{name="Blue shield shell"};mesh.vertices=vertices;mesh.colors=colors;mesh.triangles=triangles;
            mesh.RecalculateBounds();return mesh;
        }
    }
}
