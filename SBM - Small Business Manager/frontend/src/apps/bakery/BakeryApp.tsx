// src/apps/bakery/BakeryApp.tsx
// Layout shell specific for the Bakery app.

import { FoodBusinessWorkspace } from '../shared/FoodBusinessWorkspace'
import { useParams } from 'react-router-dom'

export default function BakeryApp() {
    const { businessType, businessId } = useParams()
    const type = businessType === 'restaurant' || businessType === 'pequeno-restaurante'
        ? 'restaurant'
        : businessType === 'pastry' ? 'pastry' : 'bakery'
    return <FoodBusinessWorkspace type={type} businessId={businessId} />
}
