import { apiClient } from './client';
import type { Order, CreateOrderRequest, PagedResult, OrderStatus } from '../types';

export const ordersApi = {
  list: (customerId?: string, status?: OrderStatus, page = 1, pageSize = 20) => {
    const params = new URLSearchParams({
      page: String(page),
      pageSize: String(pageSize),
      ...(customerId ? { customerId } : {}),
      ...(status ? { status } : {}),
    });
    return apiClient.get<PagedResult<Order>>(`/orders?${params}`);
  },

  get: (id: string) => apiClient.get<Order>(`/orders/${id}`),

  create: (data: CreateOrderRequest) =>
    apiClient.post<Order>('/orders', data, crypto.randomUUID()),

  updateStatus: (id: string, status: OrderStatus) =>
    apiClient.put<Order>(`/orders/${id}/status`, { status }, crypto.randomUUID()),
};
