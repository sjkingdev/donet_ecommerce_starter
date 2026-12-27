import { useQuery } from '@tanstack/react-query';
import { useParams } from '@tanstack/react-router';
import { addToBasket, money, useBasket } from '../basket.js';
import { productQuery } from '../queries.js';

export default function ProductPage() {
  const { productId } = useParams({ strict: false });
  const { data: product, isPending, error } = useQuery(productQuery(productId));
  const basket = useBasket();

  if (isPending) return <p className="status">Loading…</p>;
  if (error) return <p className="status status--error">{error.message}</p>;

  const inBasket = basket.find((line) => line.productId === product.id)?.quantity ?? 0;

  return (
    <article className="detail">
      <img className="detail__image" src={product.imageUrl || undefined} alt={product.title} />
      <div>
        <h1 className="page__title">{product.title}</h1>
        <p className="detail__price">{money(product.price)}</p>
        <p>{product.description}</p>
        <p className="status">{product.stock ? `${product.stock} in stock` : 'Sold out'}</p>
        <button className="button" disabled={!product.stock} onClick={() => addToBasket(product)}>
          Add to basket
        </button>
        {inBasket > 0 && <span className="detail__note">{inBasket} in your basket</span>}
      </div>
    </article>
  );
}
