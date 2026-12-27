import { useQuery } from '@tanstack/react-query';
import OrderCard from '../components/OrderCard.jsx';
import { ordersQuery } from '../queries.js';

export default function MyOrders() {
  const { data: orders, isPending, error } = useQuery(ordersQuery);

  if (isPending) return <p className="status">Loading…</p>;
  if (error) return <p className="status status--error">{error.message}</p>;

  return (
    <section>
      <h1 className="page__title">Your orders</h1>
      {!orders.length && <p className="status">No orders yet.</p>}
      {orders.map((order) => <OrderCard key={order.id} order={order} />)}
    </section>
  );
}
