import '@testing-library/jest-dom/vitest'
import { cleanup } from '@testing-library/react'
import 'fake-indexeddb/auto'
import { afterEach } from 'vitest'

// Polyfill Promise.try for environments that do not support it natively yet (e.g. Node.js < 22.4 / pdfjs-dist)
if (!('try' in Promise) || typeof (Promise as any).try !== 'function') {
    (Promise as any).try = function (fn: (...args: any[]) => any, ...args: any[]) {
        return new Promise(resolve => {
            resolve(fn(...args))
        })
    }
}

afterEach(() => {
    cleanup()
})

