import axios from 'axios'

export function getApiErrorMessage(error: unknown, fallback: string) {
    if (axios.isAxiosError<Record<string, unknown>>(error)) {
        const body = error.response?.data
        if (body && typeof body === 'object') {
            for (const field of ['error', 'detail', 'title']) {
                const message = body[field]
                if (typeof message === 'string' && message.trim()) return message
            }

            const errors = body.errors
            if (errors && typeof errors === 'object') {
                const messages = Object.values(errors)
                    .flatMap((value) => Array.isArray(value) ? value : [value])
                    .filter((value): value is string => typeof value === 'string' && Boolean(value.trim()))
                if (messages.length) return messages.join(' ')
            }
        }
    }
    if (axios.isAxiosError(error) && error.response) return `${fallback} (HTTP ${error.response.status}).`
    return error instanceof Error && error.message ? error.message : fallback
}
