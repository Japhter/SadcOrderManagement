import { apiClient } from './client';
import type { Customer, CreateCustomerRequest, PagedResult } from '../types';

export const customersApi = {
  list: (search?: string, page = 1, pageSize = 20) => {
    const params = new URLSearchParams({
      page: String(page),
      pageSize: String(pageSize),
      ...(search ? { search } : {}),
    });
    return apiClient.get<PagedResult<Customer>>(`/customers?${params}`);
  },

  get: (id: string) => apiClient.get<Customer>(`/customers/${id}`),

  create: (data: CreateCustomerRequest) =>
    apiClient.post<Customer>('/customers', data, crypto.randomUUID()),
};
