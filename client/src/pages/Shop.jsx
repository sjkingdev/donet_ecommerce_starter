import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { Link } from '@tanstack/react-router';
import { addToBasket, money } from '../basket.js';
import { categoriesQuery, productsQuery } from '../queries.js';

export default function Shop() {
  const [search, setSearch] = useState('');
  const [category, setCategory] = useState('');
  const { data: products, isPending, error } = useQuery(productsQuery(search, category));
  const { data: categories = [] } = useQuery(categoriesQuery);

  return (
    <section>
      <div className="filters">
        <input
          className="form__input filters__search"
          type="search"
          placeholder="Search products"
          aria-label="Search products"
          value={search}
          onChange={(event) => setSearch(event.target.value)}
        />
        <select
          className="form__input"
          aria-label="Category"
          value={category}
          onChange={(event) => setCategory(event.target.value)}
        >
          <option value="">All categories</option>
          {categories.map((name) => (
            <option key={name} value={name}>{name}</option>
          ))}
        </select>
      </div>

      {isPending && <p className="status">Loading…</p>}
      {error && <p className="status status--error">{error.message}</p>}
      {products && !products.length && <p className="status">No products found.</p>}

      <ul className="grid">
        {products?.map((product) => (
          <li key={product.id} className="product">
            <Link to="/products/$productId" params={{ productId: String(product.id) }} className="product__link">
              <img className="product__image" src={product.imageUrl || undefined} alt="" loading="lazy" />
              <span className="product__title">{product.title}</span>
            </Link>
            <span className="product__price">{money(product.price)}</span>
            <button className="button" disabled={!product.stock} onClick={() => addToBasket(product)}>
              {product.stock ? 'Add to basket' : 'Sold out'}
            </button>
          </li>
        ))}
      </ul>
    </section>
  );
}
