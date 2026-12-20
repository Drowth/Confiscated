using System;
using System.Collections.Generic;
using UnityEngine;

namespace Confiscated
{
    /// <summary>
    /// Every item the player can pick up: its picture and a short, plain line saying what it is. The inventory tooltips,
    /// the codex and the new-item pop-up all read from here. Built by Confiscated/Items/Build Item Catalogue
    /// (ItemCatalogueSetup) into Resources/ItemCatalogue.
    /// </summary>
    [CreateAssetMenu(menuName="Confiscated/Item catalogue")]
    public sealed class ItemCatalogue : ScriptableObject
    {
        [Serializable] public sealed class Item
        {
            public string id,name;
            public Sprite picture;
            [TextArea] public string blurb;
            [Tooltip("How to use it, as a key hint. Empty if it's used with F where it matters.")]
            public string use;
        }
        public Item[] items;

        static ItemCatalogue instance;
        public static ItemCatalogue Instance=>instance!=null?instance:instance=Resources.Load<ItemCatalogue>("ItemCatalogue");
        // Full game only: the ball and the RC car are added here in code, with their pictures read from
        // Resources/Art/Items, so the built catalogue asset (and with it the demo's codex) stays as it is.
        static Item[] all;
        static Item[] Merged()
        {
            if(Instance==null)return Array.Empty<Item>();
            if(DemoBuild.On)return Instance.items;
            if(all!=null&&all.Length==Instance.items.Length+3)return all;
            // Full game: one set of keys for everything (ItemHotbar), so the built asset's per-item hints are reworded on copies.
            var list=new List<Item>();
            foreach(var item in Instance.items)
            {
                string use=item.id switch{Items.Duck=>"1 to pick, left click to drop",Items.Glue=>"2 to pick, left click to glue",Items.Torch=>"5 to pick, left click to switch on",_=>item.use};
                list.Add(use==item.use?item:new Item{id=item.id,name=item.name,picture=item.picture,blurb=item.blurb,use=use});
            }
            Sprite key=null;foreach(var item in Instance.items)if(item.id==Items.StoreKey)key=item.picture;
            list.AddRange(new[]
            {
                new Item{id=Items.Ball,name="Bouncy ball",picture=Distractions.Icon("T_Item_Ball"),blurb="Throw it and he goes after it, wherever it bounces. Get to it first and you can have it back.",use="3 to pick, left click to throw"},
                new Item{id=Items.RcCar,name="RC car",picture=Distractions.Icon("T_Item_RCCar"),blurb="Drive it past him and he'll follow it. You're left standing where you were, mind. The battery lasts twenty seconds, and it's small enough to go where you can't.",use="4 to pick, left click to drive, again to stop"},
                new Item{id=Items.CabinetKey,name="Cabinet key",picture=Distractions.Icon("T_Item_CabinetKey")??key,blurb="Fetched out of the air vent by the RC car. Opens the padlocked cover on the school office key cabinet.",use=""}
            });
            return all=list.ToArray();
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ForgetMerged(){all=null;instance=null;}
        public static IReadOnlyList<Item> All=>Merged();
        public static Item Get(string id)
        {
            if(string.IsNullOrEmpty(id))return null;
            foreach(var item in Merged())if(item.id==id)return item;
            return null;
        }
    }

    /// <summary>Item ids shared by the pickups, the catalogue and the codex.</summary>
    public static class Items
    {
        public const string Phone="phone",YoYo="yoyo",Handheld="handheld",Skateboard="skateboard",Robot="robot",
            Duck="duck",Glue="glue",Sweets="sweets",Football="football",BoltCutters="boltcutters",StoreKey="storekey",
            OfficeKey="officekey",HallPass="hallpass",Newsletters="newsletters",Torch="torch",Ball="ball",RcCar="rccar",CabinetKey="cabinetkey";
        /// <summary>The five confiscated belongings, in SchoolRunController recovery-id order.</summary>
        public static readonly string[] Belongings={Phone,YoYo,Handheld,Skateboard,Robot};
        public static string For(InventoryItemKind kind)=>kind switch
        {
            InventoryItemKind.Phone=>Phone,InventoryItemKind.Football=>Football,InventoryItemKind.OfficeKey=>OfficeKey,
            InventoryItemKind.HallPass=>HallPass,InventoryItemKind.Newsletters=>Newsletters,InventoryItemKind.Torch=>Torch,_=>null
        };
    }

    /// <summary>Which items the player has ever found (kept between sessions), and the pop-up when they pick one up.</summary>
    public static class ItemCodex
    {
        const string Key="Confiscated.Codex.v1.";
        public static bool Known(string id)=>!string.IsNullOrEmpty(id)&&PlayerPrefs.GetInt(Key+id,0)==1;
        public static int KnownCount{get{int n=0;foreach(var item in ItemCatalogue.All)if(Known(item.id))n++;return n;}}
        /// <summary>A pickup from the world: the full picture-and-explanation card the first time ever, a small toast after.</summary>
        public static void PickUp(string id)
        {
            var item=ItemCatalogue.Get(id);if(item==null)return;
            bool first=!Known(id);
            if(first){PlayerPrefs.SetInt(Key+id,1);PlayerPrefs.Save();}
            ItemPopup.Show(item,first);
        }
        /// <summary>Items that arrive without being picked up (moved out of the locker, handed over): only new ones pop up.</summary>
        public static void Notice(string id){if(!Known(id))PickUp(id);}
#if UNITY_EDITOR
        public static void ForgetAll(){foreach(var item in ItemCatalogue.All)PlayerPrefs.DeleteKey(Key+item.id);}
#endif
    }
}
