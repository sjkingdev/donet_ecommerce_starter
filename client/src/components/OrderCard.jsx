import { money } from '../basket.js';

export default function OrderCard({ order, children }) {
  return (
    <article className="order">
      <header className="order__header">
        <h2 className="order__title">Order #{order.id}</h2>
        <span className={`order__status order__status--${order.status}`}>{order.status}</span>
        <time dateTime={order.createdAt}>{new Date(order.createdAt).toLocaleDateString('en-GB')}</time>
      </header>
      <ul className="order__items">
        {order.items.map((item) => (
          <li key={item.productId}>
            {item.quantity} × {item.title} ({money(item.unitPrice)})
          </li>
        ))}
      </ul>
      <p className="order__total">
        Total {money(order.total)} {order.shipping > 0 && `(includes ${money(order.shipping)} delivery)`}
      </p>
      <p className="order__address">
        {[order.name, order.address1, order.address2, order.city, order.postcode].filter(Boolean).join(', ')}
      </p>
      {children}
    </article>
  );
}
