import { BrowserRouter, Routes, Route, Link } from 'react-router-dom';
import CustomersPage from './pages/CustomersPage';
import OrdersPage from './pages/OrdersPage';
import OrderDetailPage from './pages/OrderDetailPage';

export default function App() {
  return (
    <BrowserRouter>
      <nav aria-label="Main navigation">
        <Link to="/customers">Customers</Link>{' | '}
        <Link to="/orders">Orders</Link>
      </nav>
      <main>
        <Routes>
          <Route path="/" element={<CustomersPage />} />
          <Route path="/customers" element={<CustomersPage />} />
          <Route path="/orders" element={<OrdersPage />} />
          <Route path="/orders/:id" element={<OrderDetailPage />} />
        </Routes>
      </main>
    </BrowserRouter>
  );
}
