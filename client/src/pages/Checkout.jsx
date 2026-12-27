import { useMutation, useQuery } from '@tanstack/react-query';
import { Link } from '@tanstack/react-router';
import { api } from '../api.js';
import { money, totals, useBasket } from '../basket.js';
import { providersQuery } from '../queries.js';

const fields = [
  { name: 'name', label: 'Full name', autoComplete: 'name', maxLength: 100, required: true },
  { name: 'address1', label: 'Address line 1', autoComplete: 'address-line1', maxLength: 150, required: true },
  { name: 'address2', label: 'Address line 2 (optional)', autoComplete: 'address-line2', maxLength: 150 },
  { name: 'city', label: 'Town or city', autoComplete: 'address-level2', maxLength: 80, required: true },
  { name: 'postcode', label: 'Postcode', autoComplete: 'postal-code', maxLength: 12, required: true },
];

const methods = [
  ['stripe', 'Pay by card (Stripe)'],
  ['paypal', 'Pay with PayPal'],
  ['demo', 'Demo payment (no money)'],
];

export default function Checkout() {
  const lines = useBasket();
  const { data: providers, error } = useQuery(providersQuery);
  const pay = useMutation({
    mutationFn: (body) => api('/checkout', { method: 'POST', body }),
    // Leaves the app for Stripe or PayPal
    onSuccess: ({ url }) => window.location.assign(url),
  });

  if (!lines.length) {
    return <p className="status">Your basket is empty. <Link to="/">Start shopping</Link></p>;
  }

  const onSubmit = (event) => {
    event.preventDefault();
    const address = Object.fromEntries(new FormData(event.currentTarget));
    const items = lines.map(({ productId, quantity }) => ({ productId, quantity }));
    pay.mutate({ ...address, items, provider: event.nativeEvent.submitter.value });
  };

  const busy = pay.isPending || pay.isSuccess;

  return (
    <form className="form" onSubmit={onSubmit}>
      <h1 className="page__title">Delivery address (UK)</h1>
      {fields.map(({ label, ...props }) => (
        <label key={props.name} className="form__field">
          <span className="form__label">{label}</span>
          <input className="form__input" {...props} />
        </label>
      ))}
      <p className="summary__total">To pay: {money(totals(lines).total)}</p>
      {(error || pay.error) && <p className="form__error" role="alert">{(error || pay.error).message}</p>}
      {methods
        .filter(([key]) => providers?.[key])
        .map(([key, label]) => (
          <button key={key} className="button" name="provider" value={key} disabled={busy}>{label}</button>
        ))}
    </form>
  );
}
