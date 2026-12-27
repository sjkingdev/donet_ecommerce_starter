import { keepPreviousData, QueryClient, queryOptions, useMutation, useQueryClient } from '@tanstack/react-query';
import { api } from './api.js';

export const queryClient = new QueryClient({
  defaultOptions: {
    queries: { staleTime: 30_000, retry: (count, error) => !(error.status < 500) && count < 2 },
  },
});

const get = (queryKey, path, field) =>
  queryOptions({ queryKey, queryFn: async () => (await api(path))[field] });

export const meQuery = get(['me'], '/auth/me', 'user');
export const categoriesQuery = get(['products', 'categories'], '/categories', 'categories');
export const productQuery = (id) => get(['products', String(id)], `/products/${id}`, 'product');
export const productsQuery = (search, category) => ({
  ...get(['products', 'list', search, category], `/products?${new URLSearchParams({ search, category })}`, 'products'),
  placeholderData: keepPreviousData,
});
export const providersQuery = queryOptions({ queryKey: ['providers'], queryFn: () => api('/checkout/providers') });
export const ordersQuery = get(['orders'], '/orders', 'orders');
export const adminProductsQuery = get(['admin', 'products'], '/admin/products', 'products');
export const adminOrdersQuery = get(['admin', 'orders'], '/admin/orders', 'orders');

// Admin changes: send the request, then reload admin and shop data
export function useAdminAction() {
  const client = useQueryClient();
  return useMutation({
    mutationFn: ({ path, method, body }) => api(path, { method, body }),
    onSuccess: () =>
      Promise.all(['admin', 'products'].map((key) => client.invalidateQueries({ queryKey: [key] }))),
  });
}
