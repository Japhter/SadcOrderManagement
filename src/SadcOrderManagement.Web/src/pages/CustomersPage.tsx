import React, { useEffect, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { customersApi } from '../api/customers';
import type { Customer, CreateCustomerRequest, PagedResult } from '../types';

const SADC_COUNTRIES = ['ZA','NA','LS','SZ','BW','ZW','MZ','ZM','TZ','AO','MW','MG','SC','MU','CD'];

export default function CustomersPage() {
  const [result, setResult] = useState<PagedResult<Customer> | null>(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [search, setSearch] = useState('');
  const [page, setPage] = useState(1);
  const [form, setForm] = useState<CreateCustomerRequest>({ name: '', email: '', countryCode: 'ZA' });
  const [formError, setFormError] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);
  const navigate = useNavigate();

  useEffect(() => {
    let cancelled = false;
    setLoading(true);
    setError(null);
    customersApi.list(search || undefined, page)
      .then(data => { if (!cancelled) { setResult(data); setLoading(false); } })
      .catch(err => { if (!cancelled) { setError(err.message); setLoading(false); } });
    return () => { cancelled = true; };
  }, [search, page]);

  async function handleCreate(e: React.FormEvent) {
    e.preventDefault();
    setFormError(null);
    setSubmitting(true);
    try {
      await customersApi.create(form);
      setForm({ name: '', email: '', countryCode: 'ZA' });
      setPage(1);
      setSearch('');
    } catch (err) {
      setFormError(err instanceof Error ? err.message : 'Failed to create customer');
    } finally {
      setSubmitting(false);
    }
  }

  return (
    <div>
      <h1>Customers</h1>

      <section aria-labelledby="create-customer-heading">
        <h2 id="create-customer-heading">Create Customer</h2>
        {formError && <p role="alert" style={{ color: 'red' }}>{formError}</p>}
        <form onSubmit={handleCreate}>
          <label>
            Name:{' '}
            <input
              required
              value={form.name}
              onChange={e => setForm(f => ({ ...f, name: e.target.value }))}
              aria-label="Customer name"
            />
          </label>{' '}
          <label>
            Email:{' '}
            <input
              required
              type="email"
              value={form.email}
              onChange={e => setForm(f => ({ ...f, email: e.target.value }))}
              aria-label="Customer email"
            />
          </label>{' '}
          <label>
            Country:{' '}
            <select
              value={form.countryCode}
              onChange={e => setForm(f => ({ ...f, countryCode: e.target.value }))}
              aria-label="Country code"
            >
              {SADC_COUNTRIES.map(c => <option key={c} value={c}>{c}</option>)}
            </select>
          </label>{' '}
          <button type="submit" disabled={submitting}>
            {submitting ? 'Creating...' : 'Create'}
          </button>
        </form>
      </section>

      <section aria-labelledby="list-customers-heading">
        <h2 id="list-customers-heading">Customer List</h2>
        <label>
          Search:{' '}
          <input
            value={search}
            onChange={e => { setSearch(e.target.value); setPage(1); }}
            placeholder="Name or email..."
            aria-label="Search customers"
          />
        </label>
        {loading && <p aria-live="polite">Loading...</p>}
        {error && <p role="alert" style={{ color: 'red' }}>{error}</p>}
        {result && (
          <>
            <p>Total: {result.totalCount}</p>
            <table>
              <thead>
                <tr>
                  <th>Name</th><th>Email</th><th>Country</th><th>Created</th><th></th>
                </tr>
              </thead>
              <tbody>
                {result.items.map(c => (
                  <tr key={c.id}>
                    <td>{c.name}</td>
                    <td>{c.email}</td>
                    <td>{c.countryCode}</td>
                    <td>{new Date(c.createdAt).toLocaleDateString()}</td>
                    <td>
                      <button onClick={() => navigate(`/orders?customerId=${c.id}`)}>
                        Orders
                      </button>
                    </td>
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
