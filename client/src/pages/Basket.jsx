import { Link } from '@tanstack/react-router';
import { money, removeFromBasket, setQuantity, totals, useBasket } from '../basket.js';

export default function Basket() {
  const lines = useBasket();
  const { subtotal, shipping, total } = totals(lines);

  if (!lines.length) {
    return <p className="status">Your basket is empty. <Link to="/">Start shopping</Link></p>;
  }

  return (
    <section>
      <h1 className="page__title">Basket</h1>
      <ul className="basket">
        {lines.map((line) => (
          <li key={line.productId} className="basket__line">
            <img className="basket__image" src={line.imageUrl || undefined} alt="" />
            <span className="basket__title">{line.title}</span>
            <input
              className="form__input basket__quantity"
              type="number"
              min="1"
              max={Math.min(line.stock, 20)}
              value={line.quantity}
              aria-label={`Quantity of ${line.title}`}
              onChange={(event) => setQuantity(line.productId, Number(event.target.value))}
            />
            <span>{money(line.price * line.quantity)}</span>
            <button className="button button--danger" onClick={() => removeFromBasket(line.productId)}>Remove</button>
          </li>
        ))}
      </ul>
      <div className="summary">
        <p>Subtotal: {money(subtotal)}</p>
        <p>Delivery: {shipping ? money(shipping) : 'Free'}</p>
        <p className="summary__total">Total: {money(total)}</p>
        <Link to="/checkout" className="button">Checkout</Link>
      </div>
    </section>
  );
}
