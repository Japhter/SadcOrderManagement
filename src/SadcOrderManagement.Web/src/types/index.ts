export type OrderStatus = 'Pending' | 'Paid' | 'Fulfilled' | 'Cancelled';

export interface Customer {
  id: string;
  name: string;
  email: string;
  countryCode: string;
  createdAt: string;
}

export interface OrderLineItem {
  id: string;
  productSku: string;
  quantity: number;
  unitPrice: number;
  lineTotal: number;
}

export interface Order {
  id: string;
  customerId: string;
  status: OrderStatus;
  createdAt: string;
  currencyCode: string;
  totalAmount: number;
  rowVersion: string;
  lineItems: OrderLineItem[];
}

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
  hasNextPage: boolean;
  hasPreviousPage: boolean;
}

export interface CreateCustomerRequest {
  name: string;
  email: string;
  countryCode: string;
}

export interface CreateOrderLineItemRequest {
  productSku: string;
  quantity: number;
  unitPrice: number;
}

export interface CreateOrderRequest {
  customerId: string;
  currencyCode: string;
  lineItems: CreateOrderLineItemRequest[];
}

export interface ApiError {
  error: string;
}
