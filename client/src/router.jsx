import { createRootRoute, createRoute, createRouter, Link, Outlet, redirect } from '@tanstack/react-router';
import { meQuery, queryClient } from './queries.js';
import Header from './components/Header.jsx';
import Shop from './pages/Shop.jsx';
import ProductPage from './pages/ProductPage.jsx';
import Basket from './pages/Basket.jsx';
import Checkout from './pages/Checkout.jsx';
import CheckoutReturn from './pages/CheckoutReturn.jsx';
import MyOrders from './pages/MyOrders.jsx';
import Admin from './pages/Admin.jsx';
import AuthPage from './pages/AuthPage.jsx';

const rootRoute = createRootRoute({
  component: () => (
    <>
      <Header />
      <main className="page">
        <Outlet />
      </main>
    </>
  ),
  notFoundComponent: () => (
    <p className="status">
      Page not found. <Link to="/">Back to the shop</Link>
    </p>
  ),
});

// Remembers where the visitor was heading so login can send them back
const requireUser = async ({ location }) => {
  const user = await queryClient.ensureQueryData(meQuery);
  if (!user) throw redirect({ to: '/login', search: { next: location.href } });
};

const requireAdmin = async (context) => {
  await requireUser(context);
  if (!queryClient.getQueryData(meQuery.queryKey)?.isAdmin) throw redirect({ to: '/' });
};

const route = (path, component, options = {}) =>
  createRoute({ getParentRoute: () => rootRoute, path, component, ...options });

const routeTree = rootRoute.addChildren([
  route('/', Shop),
  route('/products/$productId', ProductPage),
  route('/basket', Basket),
  route('/checkout', Checkout, { beforeLoad: requireUser }),
  route('/checkout/return', CheckoutReturn, { beforeLoad: requireUser }),
  route('/orders', MyOrders, { beforeLoad: requireUser }),
  route('/admin', Admin, { beforeLoad: requireAdmin }),
  route('/login', () => <AuthPage key="login" mode="login" />),
  route('/register', () => <AuthPage key="register" mode="register" />),
]);

export const router = createRouter({ routeTree });
