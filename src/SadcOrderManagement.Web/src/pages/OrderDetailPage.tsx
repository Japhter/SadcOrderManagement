import React, { useEffect, useState } from 'react';
import { useParams, useNavigate } from 'react-router-dom';
import { ordersApi } from '../api/orders';
import type { Order, OrderStatus } from '../types';

const TRANSITIONS: Record<OrderStatus, OrderStatus[]> = {
  Pending: ['Paid', 'Cancelled'],
  Paid: ['Fulfilled', 'Cancelled'],
  Fulfilled: [],
  Cancelled: [],
};

export default function OrderDetailPage() {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const [order, setOrder] = useState<Order | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [transitioning, setTransitioning] = useState(false);

  useEffect(() => {
    if (!id) return;
    setLoading(true);
    ordersApi.get(id)
      .then(o => { setOrder(o); setLoading(false); })
      .catch(err => { setError(err.message); setLoading(false); });
  }, [id]);

  async function handleTransition(status: OrderStatus) {
    if (!id) return;
    setTransitioning(true);
    setError(null);
    try {
      const updated = await ordersApi.updateStatus(id, status);
      setOrder(updated);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to update status');
    } finally {
      setTransitioning(false);
    }
  }

  if (loading) return <p aria-live="polite">Loading...</p>;
  if (error) return <p role="alert" style={{ color: 'red' }}>{error}</p>;
  if (!order) return <p>Order not found.</p>;

  const allowedTransitions = TRANSITIONS[order.status] ?? [];

  return (
    <div>
      <button onClick={() => navigate(-1)}>← Back</button>
      <h1>Order {order.id}</h1>

      <table>
        <tbody>
          <tr><th>Customer</th><td>{order.customerId}</td></tr>
          <tr><th>Status</th><td>{order.status}</td></tr>
          <tr><th>Currency</th><td>{order.currencyCode}</td></tr>
          <tr><th>Total</th><td>{order.totalAmount.toFixed(2)}</td></tr>
          <tr><th>Created</th><td>{new Date(order.createdAt).toLocaleString()}</td></tr>
        </tbody>
      </table>

      {allowedTransitions.length > 0 && (
        <div>
          <h2>Transition Status</h2>
          {error && <p role="alert" style={{ color: 'red' }}>{error}</p>}
          {allowedTransitions.map(s => (
            <button
              key={s}
              onClick={() => handleTransition(s)}
              disabled={transitioning}
              aria-label={`Transition to ${s}`}
            >
              {transitioning ? 'Updating...' : `→ ${s}`}
            </button>
          ))}
        </div>
      )}

      <h2>Line Items</h2>
      <table>
        <thead>
          <tr><th>SKU</th><th>Qty</th><th>Unit Price</th><th>Line Total</th></tr>
        </thead>
        <tbody>
          {order.lineItems.map(li => (
            <tr key={li.id}>
              <td>{li.productSku}</td>
              <td>{li.quantity}</td>
              <td>{li.unitPrice.toFixed(2)}</td>
              <td>{li.lineTotal.toFixed(2)}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}
