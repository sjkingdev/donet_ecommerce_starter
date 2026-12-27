import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Link, useNavigate } from '@tanstack/react-router';
import { api } from '../api.js';
import { useBasket } from '../basket.js';
import { meQuery } from '../queries.js';

const linkProps = {
  className: 'header__link',
  activeProps: { className: 'header__link header__link--active' },
};

export default function Header() {
  const { data: user } = useQuery(meQuery);
  const count = useBasket().reduce((sum, line) => sum + line.quantity, 0);
  const client = useQueryClient();
  const navigate = useNavigate();
  const logout = useMutation({
    mutationFn: () => api('/auth/logout', { method: 'POST' }),
    onSuccess: async () => {
      await navigate({ to: '/' });
      client.setQueryData(meQuery.queryKey, null);
      client.removeQueries({ queryKey: ['orders'] });
      client.removeQueries({ queryKey: ['admin'] });
    },
  });

  return (
    <header className="header">
      <Link to="/" className="header__brand">Hovian</Link>
      <nav className="header__nav">
        <Link to="/basket" {...linkProps}>Basket ({count})</Link>
        {user ? (
          <>
            <Link to="/orders" {...linkProps}>Orders</Link>
            {user.isAdmin && <Link to="/admin" {...linkProps}>Admin</Link>}
            <button className="button button--ghost" onClick={() => logout.mutate()} disabled={logout.isPending}>
              Log out
            </button>
          </>
        ) : (
          <>
            <Link to="/login" {...linkProps}>Log in</Link>
            <Link to="/register" {...linkProps}>Register</Link>
          </>
        )}
      </nav>
    </header>
  );
}
