using System;
using System.Collections.Generic;
using Duckov.Economy;
using Duckov.Economy.UI;
using ItemStatsSystem;
using UnityEngine;

namespace InfiniteStockMod
{
    public class ModBehaviour : Duckov.Modding.ModBehaviour
    {
        private readonly List<Pending> pending = new List<Pending>();

        private struct Pending
        {
            public StockShop Shop;
            public int TypeId;
            public int Frame;
        }

        private void OnEnable() => StockShop.OnItemPurchased += Purchased;

        private void OnDisable()
        {
            StockShop.OnItemPurchased -= Purchased;
            pending.Clear();
        }

        private void Purchased(StockShop shop, Item item)
        {
            if (shop == null || item == null) return;
            int id = item.TypeID;
            for (int i = 0; i < pending.Count; i++)
                if (pending[i].Shop == shop && pending[i].TypeId == id) return;
            pending.Add(new Pending { Shop = shop, TypeId = id, Frame = Time.frameCount });
        }

        private void Update()
        {
            // StockShop emits two events for the same purchase. Only react to
            // the one carrying the item, after the game's transaction has ended.
            for (int i = pending.Count - 1; i >= 0; i--)
            {
                Pending p = pending[i];
                if (p.Frame == Time.frameCount) continue;
                pending.RemoveAt(i);
                try { Refill(p.Shop, p.TypeId); }
                catch (Exception ex) { Debug.LogWarning($"[InfiniteStockMod] Refill failed: {ex}"); }
            }
        }

        private static void Refill(StockShop shop, int id)
        {
            if (shop == null || shop.entries == null) return;
            foreach (var entry in shop.entries)
            {
                if (entry == null || entry.ItemTypeID != id) continue;
                if (entry.CurrentStock < entry.MaxStock) entry.CurrentStock = entry.MaxStock;

                var view = StockShopView.Instance;
                if (view == null || !view.isActiveAndEnabled || !ReferenceEquals(view.Target, shop)) return;
                var selected = view.GetSelection();
                if (selected == null || !ReferenceEquals(selected.Target, entry)) return;
                view.RefreshStockText();
                view.RefreshInteractionButton();
                return;
            }
        }
    }
}
