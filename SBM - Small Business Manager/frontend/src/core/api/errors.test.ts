import { AxiosError, AxiosHeaders } from 'axios'
import { describe, expect, it } from 'vitest'
import { getApiErrorMessage } from './errors'

function responseError(data: unknown, status = 400) {
    return new AxiosError('Request failed', AxiosError.ERR_BAD_REQUEST, undefined, undefined, {
        data,
        status,
        statusText: 'Bad Request',
        headers: new AxiosHeaders(),
        config: { headers: new AxiosHeaders() }
    })
}

describe('getApiErrorMessage', () => {
    it('reads API errors and ASP.NET ProblemDetails', () => {
        expect(getApiErrorMessage(responseError({ error: 'Stock insuficiente.' }), 'Falhou'))
            .toBe('Stock insuficiente.')
        expect(getApiErrorMessage(responseError({ detail: 'O produto é obrigatório.' }), 'Falhou'))
            .toBe('O produto é obrigatório.')
        expect(getApiErrorMessage(responseError({ errors: { plannedFor: ['Data inválida.'] } }), 'Falhou'))
            .toBe('Data inválida.')
    })

    it('includes the HTTP status when the server has no readable error body', () => {
        expect(getApiErrorMessage(responseError({}, 500), 'Não foi possível guardar.'))
            .toBe('Não foi possível guardar. (HTTP 500).')
    })
})
