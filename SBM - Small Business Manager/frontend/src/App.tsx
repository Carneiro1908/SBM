// src/App.tsx
// Main application router

import { BrowserRouter, Routes, Route, Navigate } from 'react-router-dom'
import { useAuthStore } from './core/store/authStore'

import LoginPage from './auth/LoginPage'
import MarketingAccessPage from './auth/MarketingAccessPage'
import AdminPanel from './admin/AdminPanel'
import Home from './core/pages/Home'
import GuidePage from './core/pages/GuidePage'

import BakeryApp from './apps/bakery/BakeryApp'
import BakeryDashboard from './apps/bakery/pages/Dashboard'
import BakeryProducts from './apps/bakery/pages/Products'
import BakeryOrders from './apps/bakery/pages/Orders'
import BakeryCustomers from './apps/bakery/pages/Customers'
import BakeryInventory from './apps/bakery/pages/Inventory'
import BakeryAppointments from './apps/bakery/pages/Appointments'
import BakeryServices from './apps/bakery/pages/Services'
import BakeryProduction from './apps/bakery/pages/Production'
import BakeryStaff from './apps/bakery/pages/Staff'
import BakeryNotifications from './apps/bakery/pages/Notifications'
import BakeryFinancial from './apps/bakery/pages/Financial'
import BakeryDataExport from './apps/bakery/pages/DataExport'
import AiSetup from './apps/bakery/pages/AiSetup'
import RestaurantFloor from './apps/restaurant/RestaurantFloor'
import CustomOrders from './apps/bakery/pages/CustomOrders'
import Purchasing from './apps/bakery/pages/Purchasing'
import { AdminBusinessWorkspace, BakeryOperationsRoute, GroceryWorkspace } from './apps/shared/FoodBusinessWorkspace'

export default function App() {
    const isAuthenticated = useAuthStore((s) => s.isAuthenticated)
    const isPlatformAdmin = useAuthStore((s) => s.user?.isPlatformAdmin === true)

    return (
        <BrowserRouter>
            {isAuthenticated && isPlatformAdmin ? (
                <Routes>
                    <Route path="/admin" element={<AdminPanel />} />
                    <Route path="/admin/guide" element={<GuidePage adminMode />} />
                    <Route path="/admin/businesses/:businessType/:businessId" element={<AdminBusinessWorkspace />}>
                        <Route index element={<BakeryDashboard />} />
                        <Route path="products" element={<BakeryProducts />} />
                        <Route path="orders" element={<BakeryOrders />} />
                        <Route path="floor" element={<RestaurantFloor />} />
                        <Route path="custom-orders" element={<CustomOrders />} />
                        <Route path="purchasing" element={<Purchasing />} />
                        <Route path="appointments" element={<BakeryOperationsRoute><BakeryAppointments /></BakeryOperationsRoute>} />
                        <Route path="services" element={<BakeryOperationsRoute><BakeryServices /></BakeryOperationsRoute>} />
                        <Route path="production" element={<BakeryOperationsRoute><BakeryProduction /></BakeryOperationsRoute>} />
                        <Route path="staff" element={<BakeryStaff />} />
                        <Route path="inventory" element={<BakeryInventory />} />
                        <Route path="settings" element={<BakeryNotifications />} />
                        <Route path="notifications" element={<Navigate to="../settings" replace />} />
                        <Route path="financial" element={<BakeryFinancial />} />
                        <Route path="data-export" element={<BakeryDataExport />} />
                        <Route path="ai-setup" element={<AiSetup />} />
                        <Route path="customers" element={<BakeryCustomers />} />
                        <Route path="guide" element={<GuidePage />} />
                    </Route>
                    <Route path="*" element={<Navigate to="/admin" replace />} />
                </Routes>
            ) : <Routes>
                <Route path="/acesso-marketing" element={<MarketingAccessPage />} />
                {/* Unauthenticated routes wrapper */}
                {!isAuthenticated ? (
                    <>
                        <Route path="/login" element={<LoginPage />} />
                        <Route path="*" element={<Navigate to="/login" replace />} />
                    </>
                ) : (
                    /* Authenticated routes */
                    <>
                        <Route path="/" element={<Home />} />

                        {/* Shared Bakery, Pastry and Restaurant (BPR) workspace */}
                        <Route path="/bpr/:businessType/:businessId?" element={<BakeryApp />}>
                            <Route index element={<BakeryDashboard />} />
                            <Route path="products" element={<BakeryProducts />} />
                            <Route path="orders" element={<BakeryOrders />} />
                            <Route path="floor" element={<RestaurantFloor />} />
                            <Route path="custom-orders" element={<CustomOrders />} />
                            <Route path="purchasing" element={<Purchasing />} />
                            <Route path="appointments" element={<BakeryOperationsRoute><BakeryAppointments /></BakeryOperationsRoute>} />
                            <Route path="services" element={<BakeryOperationsRoute><BakeryServices /></BakeryOperationsRoute>} />
                            <Route path="production" element={<BakeryOperationsRoute><BakeryProduction /></BakeryOperationsRoute>} />
                            <Route path="staff" element={<BakeryStaff />} />
                            <Route path="inventory" element={<BakeryInventory />} />
                            <Route path="settings" element={<BakeryNotifications />} />
                            <Route path="notifications" element={<Navigate to="../settings" replace />} />
                            <Route path="financial" element={<BakeryFinancial />} />
                            <Route path="data-export" element={<BakeryDataExport />} />
                            <Route path="ai-setup" element={<AiSetup />} />
                            <Route path="customers" element={<BakeryCustomers />} />
                            <Route path="guide" element={<GuidePage />} />
                        </Route>
                        <Route path="/mercearia" element={<GroceryWorkspace />}>
                            <Route index element={<BakeryDashboard />} />
                            <Route path="products" element={<BakeryProducts />} />
                            <Route path="orders" element={<BakeryOrders />} />
                            <Route path="staff" element={<BakeryStaff />} />
                            <Route path="inventory" element={<BakeryInventory />} />
                            <Route path="purchasing" element={<Purchasing />} />
                            <Route path="settings" element={<BakeryNotifications />} />
                            <Route path="financial" element={<BakeryFinancial />} />
                            <Route path="data-export" element={<BakeryDataExport />} />
                            <Route path="ai-setup" element={<AiSetup />} />
                            <Route path="customers" element={<BakeryCustomers />} />
                            <Route path="guide" element={<GuidePage />} />
                        </Route>
                        <Route path="/frutaria/*" element={<Navigate to="/mercearia" replace />} />
                        <Route path="/bakery/*" element={<Navigate to="/bpr/bakery" replace />} />
                        <Route path="/pastry/*" element={<Navigate to="/bpr/pastry" replace />} />
                        <Route path="/restaurant" element={<Navigate to="/bpr/restaurant" replace />} />
                        <Route path="/restaurant/:businessId" element={<RestaurantFloor />} />

                        {/* Catch-all */}
                        <Route path="*" element={<Navigate to="/" replace />} />
                    </>
                )}
            </Routes>}
        </BrowserRouter>
    )
}
