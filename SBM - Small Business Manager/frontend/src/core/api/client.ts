import axios, { type InternalAxiosRequestConfig } from 'axios'
import { useAuthStore } from '../store/authStore'
import { installAuthRefresh } from './authRefresh'
import { installOfflineSupport } from './offline/installOfflineSupport'
export { discardPendingWrite, retryPendingWrite } from './offline/sync'

const jsonHeaders = { 'Content-Type': 'application/json' }

export const authApi = axios.create({
    baseURL: import.meta.env.VITE_AUTH_API_URL ?? '',
    withCredentials: true,
    headers: jsonHeaders
})

export const bprApi = axios.create({
    baseURL: import.meta.env.VITE_BPR_API_URL ?? '',
    withCredentials: false,
    headers: jsonHeaders
})

export const groceryApi = axios.create({
    baseURL: import.meta.env.VITE_GROCERY_API_URL ?? '',
    withCredentials: false,
    headers: jsonHeaders
})

// Restaurant operations use a dedicated API and database, independently of bakery data.
export const restaurantApi = axios.create({
    baseURL: import.meta.env.VITE_RESTAURANT_API_URL ?? '',
    withCredentials: false,
    headers: jsonHeaders
})

function attachAccessToken(config: InternalAxiosRequestConfig) {
    const token = useAuthStore.getState().accessToken
    if (token) config.headers.Authorization = `Bearer ${token}`
    return config
}

function routeGroceryWorkspace(config: InternalAxiosRequestConfig) {
    const path = window.location.pathname
    if (!path.startsWith('/mercearia') && !path.startsWith('/frutaria')) return config

    if (config.url?.startsWith('/api/bpr/')) {
        config.url = config.url.replace('/api/bpr/', '/api/groceries/')
    } else if (config.url?.startsWith('/api/products/')) {
        config.url = config.url.replace('/api/products/', '/api/grocery-products/')
    }
    return config
}

authApi.interceptors.request.use(attachAccessToken)
bprApi.interceptors.request.use(attachAccessToken)
groceryApi.interceptors.request.use(attachAccessToken)
restaurantApi.interceptors.request.use(attachAccessToken)
bprApi.interceptors.request.use(routeGroceryWorkspace)

installOfflineSupport(bprApi)
installAuthRefresh(authApi, bprApi, groceryApi)
installAuthRefresh(authApi, restaurantApi)
