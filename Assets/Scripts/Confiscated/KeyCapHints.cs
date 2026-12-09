using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
namespace Confiscated
{
    /// <summary>Drawn key caps and mouse buttons for control hints (Resources/Art/UI). Falls back to plain text if the art is missing.</summary>
    public static class KeyCapHints
    {
        static readonly string[] Caps={"F","Q","E","1","2","SHIFT","SPACE","TAB"};
        // Opaque bounds of each drawn cap in the 256 px cells (x, y from bottom, w, h), so sprites crop tight.
        static readonly RectInt[] CapRects={new RectInt(34,34,188,188),new RectInt(290,34,188,188),new RectInt(546,34,188,188),new RectInt(802,34,188,188),new RectInt(1058,34,188,188),new RectInt(1292,40,232,176),new RectInt(1548,40,232,176),new RectInt(1826,34,188,188)};
        static readonly RectInt[] MouseRects={new RectInt(63,23,129,210),new RectInt(319,23,129,210)};
        static readonly Dictionary<string,Sprite> sprites=new Dictionary<string,Sprite>();
        static Sprite Get(string key)
        {
            if(sprites.Count==0)
            {
                var caps=Resources.Load<Texture2D>("Art/UI/T_UI_KeyCaps");var mouse=Resources.Load<Texture2D>("Art/UI/T_UI_MouseButtons");
                if(caps!=null)for(int i=0;i<Caps.Length;i++)sprites[Caps[i]]=Cell(caps,CapRects[i]);
                if(mouse!=null){sprites["LMB"]=Cell(mouse,MouseRects[0]);sprites["RMB"]=Cell(mouse,MouseRects[1]);}
            }
            return sprites.TryGetValue(key,out var s)?s:null;
        }
        static Sprite Cell(Texture2D t,RectInt r)=>Sprite.Create(t,new Rect(r.x,r.y,r.width,r.height),new Vector2(.5f,.5f),100);
        static Sprite blank;
        static readonly Color CapInk=new(.1f,.16f,.29f);
        /// <summary>Full game: keys without their own drawing (T, G, C...) get a blank drawn cap with the letter written on. The demo keeps plain text.</summary>
        static Sprite Blank(string key)
        {
            if(DemoBuild.On||key.Length>3||key=="LMB"||key=="RMB")return null;
            if(blank==null){var t=Resources.Load<Texture2D>("Art/UI/T_UI_KeyCapBlank");if(t!=null)blank=Cell(t,new RectInt(34,34,188,188));}
            return blank;
        }
        /// <summary>One drawn key cap (or mouse button), <paramref name="height"/> tall, sized by a LayoutElement. Null if there's no art for it.</summary>
        public static RectTransform Cap(Transform parent,string key,float height)
        {
            var sprite=Get(key);var spare=sprite==null?Blank(key):null;
            if(sprite==null&&spare==null)return null;
            var go=new GameObject(key,typeof(RectTransform),typeof(Image),typeof(LayoutElement));go.transform.SetParent(parent,false);
            var image=go.GetComponent<Image>();image.sprite=sprite??spare;image.preserveAspect=true;image.raycastTarget=false;
            var e=go.GetComponent<LayoutElement>();e.preferredHeight=height;e.preferredWidth=height*image.sprite.rect.width/image.sprite.rect.height;
            var rect=go.GetComponent<RectTransform>();rect.sizeDelta=new Vector2(e.preferredWidth,height);
            if(spare!=null)
            {
                var letter=new GameObject("Letter",typeof(RectTransform),typeof(Text));letter.transform.SetParent(go.transform,false);
                var r=letter.GetComponent<RectTransform>();r.anchorMin=new Vector2(.12f,.2f);r.anchorMax=new Vector2(.88f,.92f);r.offsetMin=r.offsetMax=Vector2.zero;
                var t=letter.GetComponent<Text>();t.font=SchoolTypography.Font;t.fontStyle=FontStyle.Bold;t.text=key;t.color=CapInk;t.alignment=TextAnchor.MiddleCenter;t.raycastTarget=false;
                t.resizeTextForBestFit=true;t.resizeTextMinSize=6;t.resizeTextMaxSize=Mathf.Max(8,Mathf.RoundToInt(height*.62f));t.horizontalOverflow=HorizontalWrapMode.Overflow;
            }
            return rect;
        }

        /// <summary>One left-aligned row: each hint is its keys (joined by "/") then a short label, e.g. ("F", "interact").</summary>
        public static RectTransform Row(Transform parent,float height,int fontSize,Color color,params (string keys,string label)[] hints)
        {
            var row=new GameObject("Key hints",typeof(RectTransform),typeof(HorizontalLayoutGroup)).GetComponent<RectTransform>();row.SetParent(parent,false);
            var layout=row.GetComponent<HorizontalLayoutGroup>();layout.childAlignment=TextAnchor.MiddleLeft;layout.spacing=height*.12f;
            layout.childControlWidth=layout.childControlHeight=true;layout.childForceExpandWidth=layout.childForceExpandHeight=false;
            for(int h=0;h<hints.Length;h++)
            {
                var keys=hints[h].keys.Split(' ');
                for(int k=0;k<keys.Length;k++)
                {
                    if(k>0)Label(row,"/",height,fontSize,color);
                    if(Cap(row,keys[k],height)==null)Label(row,keys[k],height,fontSize,color);
                }
                Label(row,hints[h].label+(h<hints.Length-1?"   ":""),height,fontSize,color);
            }
            return row;
        }
        static void Label(Transform row,string text,float height,int fontSize,Color color)
        {
            var go=new GameObject("Text",typeof(RectTransform),typeof(Text),typeof(LayoutElement));go.transform.SetParent(row,false);
            var t=go.GetComponent<Text>();t.font=SchoolTypography.Font;t.fontSize=fontSize;t.color=color;t.text=text;t.alignment=TextAnchor.MiddleLeft;t.raycastTarget=false;
            t.horizontalOverflow=HorizontalWrapMode.Overflow;go.GetComponent<LayoutElement>().preferredHeight=height;
        }
    }
}
