import { useSyncExternalStore } from 'react';

// The basket lives in the browser; the server re-prices everything at checkout
const KEY = 'hovian-basket';
const listeners = new Set();

const load = () => {
  try {
    const saved = JSON.parse(localStorage.getItem(KEY));
    return Array.isArray(saved) ? saved : [];
  } catch {
    return [];
  }
};

let lines = load();

function set(next) {
  lines = next;
  try {
    localStorage.setItem(KEY, JSON.stringify(lines));
  } catch {
    // storage unavailable: keep the basket in memory
  }
  listeners.forEach((listener) => listener());
}

const subscribe = (listener) => {
  listeners.add(listener);
  return () => listeners.delete(listener);
};

export const useBasket = () => useSyncExternalStore(subscribe, () => lines);

const limit = (quantity, stock) => Math.max(1, Math.min(quantity, stock, 20));

export function addToBasket(product) {
  const found = lines.find((line) => line.productId === product.id);
  const { title, price, imageUrl, stock } = product;
  const line = { productId: product.id, title, price, imageUrl, stock, quantity: limit((found?.quantity ?? 0) + 1, stock) };
  set(found ? lines.map((l) => (l === found ? line : l)) : [...lines, line]);
}

export const setQuantity = (productId, quantity) =>
  set(lines.map((l) => (l.productId === productId ? { ...l, quantity: limit(quantity, l.stock) } : l)));

export const removeFromBasket = (productId) => set(lines.filter((l) => l.productId !== productId));

export const clearBasket = () => set([]);

export const totals = (items) => {
  // Work in pence to avoid floating point errors
  const subtotal = items.reduce((sum, l) => sum + Math.round(l.price * 100) * l.quantity, 0);
  const shipping = subtotal === 0 || subtotal >= 5000 ? 0 : 499;
  return { subtotal: subtotal / 100, shipping: shipping / 100, total: (subtotal + shipping) / 100 };
};

export const money = (value) => new Intl.NumberFormat('en-GB', { style: 'currency', currency: 'GBP' }).format(value);
