import { useEffect } from 'react';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { Link, useSearch } from '@tanstack/react-router';
import { api } from '../api.js';
import { clearBasket } from '../basket.js';
import OrderCard from '../components/OrderCard.jsx';

export default function CheckoutReturn() {
  const { order: orderId } = useSearch({ strict: false });
  const client = useQueryClient();
  // A query, so React only sends one confirmation even in StrictMode
  const { data: order, isPending, error, refetch, isFetching } = useQuery({
    queryKey: ['confirm', orderId],
    queryFn: async () => (await api(`/orders/${Number(orderId)}/confirm`, { method: 'POST' })).order,
    staleTime: Infinity,
    retry: false,
  });
  const paid = order && order.status !== 'pending';

  useEffect(() => {
    if (!paid) return;
    clearBasket();
    client.invalidateQueries({ queryKey: ['orders'] });
    client.invalidateQueries({ queryKey: ['products'] });
  }, [paid, client]);

  if (isPending) return <p className="status">Checking your payment…</p>;

  if (error || !paid) {
    return (
      <section>
        <p className="status status--error">{error?.message ?? 'Payment has not been confirmed yet.'}</p>
        <button className="button" onClick={() => refetch()} disabled={isFetching}>Check again</button>{' '}
        <Link to="/basket">Back to basket</Link>
      </section>
    );
  }

  return (
    <section>
      <h1 className="page__title">Thank you for your order</h1>
      <OrderCard order={order} />
      <Link to="/">Continue shopping</Link>
    </section>
  );
}
