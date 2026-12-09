import type { ComponentType } from 'react'
import type { FoodBusinessConfig } from '../apps/shared/FoodBusinessWorkspace'

/**
 * Build-time allowlist for customer-specific UI. Add reviewed, first-party
 * components here and key them by the tenant's immutable company ID. Never
 * download JavaScript, use eval, or accept component paths from tenant data.
 */
export type ClientExtensionProps = { workspace: FoodBusinessConfig }
export type ClientExtension = ComponentType<ClientExtensionProps>

const CLIENT_EXTENSIONS: Readonly<Record<string, ClientExtension>> = Object.freeze({
    // 'immutable-company-id': AcmeBakeryExtension,
})

export function getClientExtension(companyId: string): ClientExtension | null {
    return CLIENT_EXTENSIONS[companyId] ?? null
}
