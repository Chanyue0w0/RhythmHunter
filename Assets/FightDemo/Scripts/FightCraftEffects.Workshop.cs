using UnityEngine;

namespace RhythmHunter.FightDemo
{
    internal sealed partial class FightCraftEffects
    {
        // Split the existing 76-cell idle pose along its silhouette at the wrist.
        // Both pieces sample the original texture, including the hammer's jewel.
        Transform torso, mallet;
        SpriteRenderer smithSource;
        Sprite anvil;
        bool hiddenBeforeStrike;
        float cellSize;
        const float Contact = .34f;

        Transform Piece(Sprite pose, bool weapon)
        {
            var piece = new GameObject(weapon ? "Smith hammer" : "Smith stance").transform;
            piece.SetParent(smithSource.transform,false);
            piece.gameObject.SetActive(false);
            Rect rect = pose.rect;
            float cell = rect.width / 76f;
            // Rects share the original texture and material. Keep their edges on pixel boundaries.
            void Band(int top, int bottom, int cut)
            {
                float x = weapon ? 0 : cut * cell, y = (76-bottom)*cell;
                var region = new Rect(rect.x+x, rect.y+y, weapon ? cut*cell : rect.width-x, (bottom-top)*cell);
                var sprite = Sprite.Create(pose.texture, region, Vector2.zero, pose.pixelsPerUnit,
                    0, SpriteMeshType.FullRect);
                art.Add(sprite);
                var r = new GameObject("Band").AddComponent<SpriteRenderer>();
                r.transform.SetParent(piece,false);
                r.transform.localPosition = (new Vector2(x,y) - pose.pivot) / pose.pixelsPerUnit;
                r.sharedMaterial = smithSource.sharedMaterial;
                r.sprite = sprite;
                r.sortingLayerID = smithSource.sortingLayerID;
                r.sortingOrder = smithSource.sortingOrder + (weapon ? 1 : 0);
            }
            Band(24,34,33); Band(34,37,32); Band(37,39,30);
            Band(39,42,29); Band(42,43,30); Band(43,44,31);
            if (!weapon) Band(44,52,27);
            return piece;
        }

        void BeginStrike(FightUnitSlot actor)
        {
            EndStrike();
            var animator = actor.CombatAnimator;
            if (!animator || !animator.TargetRenderer || animator.Frames.Count == 0) return;
            var pose = animator.Frames[0];
            if (!pose || pose.packed || pose.rect.width != pose.rect.height) return;
            if (smithSource != animator.TargetRenderer || !torso || !mallet)
            {
                if (torso) Object.Destroy(torso.gameObject);
                if (mallet) Object.Destroy(mallet.gameObject);
                smithSource = animator.TargetRenderer;
                cellSize = pose.rect.width / (76 * pose.pixelsPerUnit);
                torso = Piece(pose,false);
                mallet = Piece(pose,true);
                if (!anvil) anvil = Anvil();
            }
            hiddenBeforeStrike = smithSource.forceRenderingOff;
            smithSource.forceRenderingOff = true;
            torso.gameObject.SetActive(true);
            mallet.gameObject.SetActive(true);
        }

        void EndStrike()
        {
            if (torso && torso.gameObject.activeSelf && smithSource) smithSource.forceRenderingOff = hiddenBeforeStrike;
            if (torso) torso.gameObject.SetActive(false);
            if (mallet) mallet.gameObject.SetActive(false);
        }

        void Smith(Burst b)
        {
            if (!smithSource || !torso || !mallet) return;
            float t = b.time;
            float unit = cellSize;
            Vector3 Cell(float x, float y) => new Vector3(x-38,54-y,0)*unit;
            // The wrist remains attached through anticipation, contact, recoil and recovery.
            float wind = Mathf.SmoothStep(0,1,t/.14f);
            float swing = Mathf.Pow(Mathf.InverseLerp(.14f, Contact, t),2.4f);
            float rebound = Mathf.SmoothStep(0,1,(t-Contact)/.15f);
            float recover = Mathf.SmoothStep(0,1,(t-.54f)/.43f);
            float degrees = (-25*wind + 71*swing - 17*rebound)*(1-recover);
            float lean = (-wind + 3*swing - rebound)*(1-recover);
            torso.localRotation = Quaternion.Euler(0,0,lean*2.3f);
            torso.localPosition = Vector3.down * (unit * lean * .45f);
            Vector3 wrist = Cell(29,43);
            Quaternion turn = Quaternion.Euler(0,0,degrees);
            mallet.localRotation = turn;
            Vector3 pull = new Vector3(4,3,0) * (unit * swing * (1-recover));
            mallet.localPosition = torso.localPosition + torso.localRotation*wrist - turn*wrist + pull;
            var tr = smithSource.transform;
            Vector3 surface = tr.TransformPoint(Cell(19,44));
            float pixel = tr.TransformVector(Vector3.right*unit).magnitude;
            float fade = Mathf.Min(Mathf.Clamp01(t/.08f),Mathf.Clamp01((1-t)/.18f));
            Stamp(At(surface,0,-pixel*5),new Color(1,1,1,fade),pixel,pixel,sprite:anvil,order:107);
            if (t < Contact)
            {
                float heat = .18f+.4f*swing;
                Stamp(surface,new Color(1,.38f,.02f,heat),.95f,.47f,sprite:glow,order:108);
                return;
            }
            float u = (t-Contact)/(1-Contact);
            Sparks(surface,u,1.22f,.5f);
            float flash = Mathf.Clamp01(1-u*4);
            Star(surface,.43f*flash,Color.white);
            for (int i=0; i<5; i++)
            {
                float f = Mathf.Clamp01(u*1.38f-i*.045f);
                Star(At(Vector3.Lerp(surface,b.end,f),0,1.35f*Mathf.Sin(f*Mathf.PI)),(.2f-.027f*i)*(1-u*u),i==0 ? Color.white : Gold);
            }
        }

        Sprite Anvil()
        {
            string[] rows = {
                "......###########.....",
                ".....#ooywwyyyrro#....",
                ".#####################",
                "#wwhhhhhhhllhhhhhhlld#",
                ".#llmmmmmmmlmmmlmmmdd#",
                "..##dddddmlmmmlmddd##.",
                "....####dmlmmmd####...",
                "........#dmlmd#.......",
                ".......#mdlmmdm#......",
                "......#hlmmdddml#.....",
                ".....#dddddmmdddd#....",
                ".....#############...."
            };
            var texture = Canvas(22);
            for (int y=0;y<rows.Length;y++)
                for (int x=0;x<rows[y].Length;x++)
                    texture.SetPixel(x,17-y,rows[y][x] switch
                    {
                        '#' => Ink, 'w' => Color.white, 'o' => new Color32(237,83,24,255),
                        'r' => new Color32(255,145,31,255), 'y' => new Color32(255,228,98,255),
                        'h' => new Color32(209,222,231,255), 'l' => new Color32(150,164,190,255),
                        'm' => new Color32(83,86,114,255), 'd' => new Color32(48,42,66,255), _ => Color.clear
                    });
            texture.Apply(false,true);
            return Make(texture,1);
        }
    }
}
