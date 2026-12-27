import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import OrderCard from '../components/OrderCard.jsx';
import { adminOrdersQuery, adminProductsQuery, useAdminAction } from '../queries.js';

const blank = { title: '', description: '', category: '', price: '', stock: 0, imageUrl: '', isActive: true };

function ProductForm({ product, onDone }) {
  const action = useAdminAction();
  const isNew = !product.id;

  const onSubmit = (event) => {
    event.preventDefault();
    const form = new FormData(event.currentTarget);
    const body = {
      ...Object.fromEntries(form),
      price: Number(form.get('price')),
      stock: Number(form.get('stock')),
      isActive: form.has('isActive'),
    };
    action.mutate(
      { path: isNew ? '/admin/products' : `/admin/products/${product.id}`, method: isNew ? 'POST' : 'PUT', body },
      { onSuccess: onDone },
    );
  };

  const input = (name, label, props) => (
    <label className="form__field">
      <span className="form__label">{label}</span>
      <input className="form__input" name={name} defaultValue={product[name]} {...props} />
    </label>
  );

  return (
    <form className="form form--wide admin__form" onSubmit={onSubmit}>
      {input('title', 'Title', { required: true, maxLength: 150 })}
      {input('category', 'Category', { required: true, maxLength: 60 })}
      {input('price', 'Price (£)', { type: 'number', step: '0.01', min: '0.5', required: true })}
      {input('stock', 'Stock', { type: 'number', min: '0', required: true })}
      {input('imageUrl', 'Image address (https)', { type: 'url', maxLength: 500 })}
      <label className="form__field">
        <span className="form__label">Description</span>
        <textarea className="form__input" name="description" rows="4" defaultValue={product.description} />
      </label>
      <label className="form__check">
        <input type="checkbox" name="isActive" defaultChecked={product.isActive} />
        Show in shop
      </label>
      {action.error && <p className="form__error" role="alert">{action.error.message}</p>}
      <div className="admin__actions">
        <button className="button" disabled={action.isPending}>Save</button>
        <button type="button" className="button button--ghost" onClick={onDone}>Cancel</button>
      </div>
    </form>
  );
}

function Products() {
  const { data: products, isPending, error } = useQuery(adminProductsQuery);
  const [editing, setEditing] = useState(null);

  if (isPending) return <p className="status">Loading…</p>;
  if (error) return <p className="status status--error">{error.message}</p>;

  return (
    <>
      {editing ? (
        <ProductForm key={editing.id ?? 'new'} product={editing} onDone={() => setEditing(null)} />
      ) : (
        <button className="button" onClick={() => setEditing(blank)}>Add product</button>
      )}
      <ul className="admin__list">
        {products.map((product) => (
          <li key={product.id} className="admin__row">
            <span className="admin__name">
              {product.title} {!product.isActive && '(hidden)'}
            </span>
            <span>£{product.price.toFixed(2)}</span>
            <span>{product.stock} in stock</span>
            <button
              className="button button--ghost"
              onClick={() => {
                setEditing(product);
                window.scrollTo({ top: 0 });
              }}
            >
              Edit
            </button>
          </li>
        ))}
      </ul>
    </>
  );
}

function OrderList() {
  const { data: orders, isPending, error } = useQuery(adminOrdersQuery);
  const action = useAdminAction();

  if (isPending) return <p className="status">Loading…</p>;
  if (error) return <p className="status status--error">{error.message}</p>;
  if (!orders.length) return <p className="status">No paid orders yet.</p>;

  return (
    <>
      {action.error && <p className="status status--error">{action.error.message}</p>}
      {orders.map((order) => (
        <OrderCard key={order.id} order={order}>
          {order.status === 'paid' && (
            <button
              className="button"
              disabled={action.isPending}
              onClick={() => action.mutate({ path: `/admin/orders/${order.id}/ship`, method: 'PATCH' })}
            >
              Mark as shipped
            </button>
          )}
        </OrderCard>
      ))}
    </>
  );
}

export default function Admin() {
  const [tab, setTab] = useState('products');

  return (
    <section className="admin">
      <h1 className="page__title">Admin</h1>
      <div className="admin__actions">
        {['products', 'orders'].map((name) => (
          <button key={name} className={tab === name ? 'button' : 'button button--ghost'} onClick={() => setTab(name)}>
            {name === 'products' ? 'Products' : 'Orders'}
          </button>
        ))}
      </div>
      {tab === 'products' ? <Products /> : <OrderList />}
    </section>
  );
}
