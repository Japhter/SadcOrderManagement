import React, { useEffect, useState } from 'react';
import { useNavigate, useSearchParams } from 'react-router-dom';
import { ordersApi } from '../api/orders';
import { customersApi } from '../api/customers';
import type { Order, Customer, PagedResult, CreateOrderRequest, OrderStatus } from '../types';

const CURRENCY_BY_COUNTRY: Record<string, string[]> = {
  ZA: ['ZAR'], NA: ['NAD','ZAR'], LS: ['LSL','ZAR'], SZ: ['SZL','ZAR'],
  BW: ['BWP'], ZW: ['ZWL','USD'], MZ: ['MZN'], ZM: ['ZMW'], TZ: ['TZS'],
  AO: ['AOA'], MW: ['MWK'], MG: ['MGA'], SC: ['SCR'], MU: ['MUR'], CD: ['CDF'],
};
const ORDER_STATUSES: OrderStatus[] = ['Pending', 'Paid', 'Fulfilled', 'Cancelled'];

export default function OrdersPage() {
  const navigate = useNavigate();
  const [searchParams] = useSearchParams();
  const filterCustomerId = searchParams.get('customerId') ?? undefined;

  const [result, setResult] = useState<PagedResult<Order> | null>(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [statusFilter, setStatusFilter] = useState<OrderStatus | ''>('');
  const [page, setPage] = useState(1);

  const [customers, setCustomers] = useState<Customer[]>([]);
  const [form, setForm] = useState<CreateOrderRequest>({
    customerId: filterCustomerId ?? '',
    currencyCode: 'ZAR',
    lineItems: [{ productSku: '', quantity: 1, unitPrice: 0 }],
  });
  const [formError, setFormError] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);

  useEffect(() => {
    customersApi.list(undefined, 1, 100)
      .then(r => setCustomers(r.items))
      .catch(() => { });
  }, []);

  useEffect(() => {
    let cancelled = false;
    setLoading(true);
    setError(null);
    ordersApi.list(filterCustomerId, statusFilter || undefined, page)
      .then(data => { if (!cancelled) { setResult(data); setLoading(false); } })
      .catch(err => { if (!cancelled) { setError(err.message); setLoading(false); } });
    return () => { cancelled = true; };
  }, [filterCustomerId, statusFilter, page]);

  const selectedCustomer = customers.find(c => c.id === form.customerId);
  const availableCurrencies = selectedCustomer
    ? (CURRENCY_BY_COUNTRY[selectedCustomer.countryCode] ?? ['ZAR'])
    : ['ZAR'];

  function addLineItem() {
    setForm(f => ({ ...f, lineItems: [...f.lineItems, { productSku: '', quantity: 1, unitPrice: 0 }] }));
  }

  function removeLineItem(idx: number) {
    setForm(f => ({ ...f, lineItems: f.lineItems.filter((_, i) => i !== idx) }));
  }

  function updateLineItem(idx: number, field: string, value: string | number) {
    setForm(f => ({
      ...f,
      lineItems: f.lineItems.map((li, i) => i === idx ? { ...li, [field]: value } : li),
    }));
  }

  async function handleCreate(e: React.FormEvent) {
    e.preventDefault();
    setFormError(null);
    setSubmitting(true);
    try {
      const order = await ordersApi.create(form);
      if (order) navigate(`/orders/${order.id}`);
    } catch (err) {
      setFormError(err instanceof Error ? err.message : 'Failed to create order');
    } finally {
      setSubmitting(false);
    }
  }

  return (
    <div>
      <h1>Orders</h1>

      <section aria-labelledby="create-order-heading">
        <h2 id="create-order-heading">Create Order</h2>
        {formError && <p role="alert" style={{ color: 'red' }}>{formError}</p>}
        <form onSubmit={handleCreate}>
          <label>
            Customer:{' '}
            <select
              required
              value={form.customerId}
              onChange={e => setForm(f => ({ ...f, customerId: e.target.value, currencyCode: '' }))}
              aria-label="Select customer"
            >
              <option value="">-- select --</option>
              {customers.map(c => (
                <option key={c.id} value={c.id}>{c.name} ({c.countryCode})</option>
              ))}
            </select>
          </label>{' '}
          <label>
            Currency:{' '}
            <select
              required
              value={form.currencyCode}
              onChange={e => setForm(f => ({ ...f, currencyCode: e.target.value }))}
              aria-label="Currency code"
            >
              {availableCurrencies.map(c => <option key={c} value={c}>{c}</option>)}
            </select>
          </label>

          <fieldset>
            <legend>Line Items</legend>
            {form.lineItems.map((li, idx) => (
              <div key={idx}>
                <label>
                  SKU:{' '}
                  <input
                    required
                    value={li.productSku}
                    onChange={e => updateLineItem(idx, 'productSku', e.target.value)}
                    aria-label={`SKU for line item ${idx + 1}`}
                  />
                </label>{' '}
                <label>
                  Qty:{' '}
                  <input
                    type="number"
                    min={1}
                    required
                    value={li.quantity}
                    onChange={e => updateLineItem(idx, 'quantity', Number(e.target.value))}
                    aria-label={`Quantity for line item ${idx + 1}`}
                  />
                </label>{' '}
                <label>
                  Price:{' '}
                  <input
                    type="number"
                    min={0}
                    step="0.01"
                    required
                    value={li.unitPrice}
                    onChange={e => updateLineItem(idx, 'unitPrice', Number(e.target.value))}
                    aria-label={`Unit price for line item ${idx + 1}`}
                  />
                </label>{' '}
                {form.lineItems.length > 1 && (
                  <button type="button" onClick={() => removeLineItem(idx)} aria-label={`Remove line item ${idx + 1}`}>
                    Remove
                  </button>
                )}
              </div>
            ))}
            <button type="button" onClick={addLineItem}>+ Add Line Item</button>
          </fieldset>

          <button type="submit" disabled={submitting}>
            {submitting ? 'Creating...' : 'Create Order'}
          </button>
        </form>
      </section>

      <section aria-labelledby="orders-list-heading">
        <h2 id="orders-list-heading">Orders</h2>
        <label>
          Status filter:{' '}
          <select
            value={statusFilter}
            onChange={e => { setStatusFilter(e.target.value as OrderStatus | ''); setPage(1); }}
            aria-label="Filter by status"
          >
            <option value="">All</option>
            {ORDER_STATUSES.map(s => <option key={s} value={s}>{s}</option>)}
          </select>
        </label>
        {loading && <p aria-live="polite">Loading...</p>}
        {error && <p role="alert" style={{ color: 'red' }}>{error}</p>}
        {result && (
          <>
            <p>Total: {result.totalCount}</p>
            <table>
              <thead>
                <tr>
                  <th>ID</th><th>Customer</th><th>Status</th><th>Currency</th><th>Total</th><th>Created</th>
                </tr>
              </thead>
              <tbody>
                {result.items.map(o => (
                  <tr key={o.id} style={{ cursor: 'pointer' }} onClick={() => navigate(`/orders/${o.id}`)}>
                    <td>{o.id.substring(0, 8)}…</td>
                    <td>{o.customerId.substring(0, 8)}…</td>
                    <td>{o.status}</td>
                    <td>{o.currencyCode}</td>
                    <td>{o.totalAmount.toFixed(2)}</td>
                    <td>{new Date(o.createdAt).toLocaleDateString()}</td>
                  </tr>
                ))}
              </tbody>
            </table>
            <div>
              <button disabled={!result.hasPreviousPage} onClick={() => setPage(p => p - 1)}>
                Previous
              </button>{' '}
              Page {result.page} / {result.totalPages}{' '}
              <button disabled={!result.hasNextPage} onClick={() => setPage(p => p + 1)}>
                Next
              </button>
            </div>
          </>
        )}
      </section>
    </div>
  );
}
