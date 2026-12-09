// @vitest-environment node

// Polyfill Promise.try for environments that do not support it natively yet (e.g. Node.js < 22.4 / pdfjs-dist)
if (!('try' in Promise) || typeof (Promise as any).try !== 'function') {
    (Promise as any).try = function (fn: (...args: any[]) => any, ...args: any[]) {
        return new Promise(resolve => {
            resolve(fn(...args))
        })
    }
}

import { describe, expect, it } from 'vitest'
import { GlobalWorkerOptions } from 'pdfjs-dist/legacy/build/pdf.mjs'
import { readFile } from 'node:fs/promises'
import { readPosFile } from './posFileReader'

GlobalWorkerOptions.workerSrc = new URL(
    '../../../../node_modules/pdfjs-dist/legacy/build/pdf.worker.min.mjs',
    import.meta.url
).toString()


const csvFile = (name: string, content: string) => {
    const file = new File([content], name, { type: 'text/csv' })
    Object.defineProperty(file, 'text', { value: async () => content })
    return file
}

type PdfCell = { text: string; x: number }
type PdfRow = { y: number; cells: PdfCell[] }

function createSearchablePdf(rows: PdfRow[]): ArrayBuffer {
    const escapePdfText = (text: string) => text
        .replace(/\\/g, '\\\\')
        .replace(/\(/g, '\\(')
        .replace(/\)/g, '\\)')
        .replace(/\u20ac/g, '\\200')
    const commands = rows.flatMap(row => row.cells.map(cell =>
        `BT /F1 10 Tf 1 0 0 1 ${cell.x} ${row.y} Tm (${escapePdfText(cell.text)}) Tj ET`
    )).join('\n')
    const content = `${commands}\n`
    const objects = [
        '<< /Type /Catalog /Pages 2 0 R >>',
        '<< /Type /Pages /Kids [3 0 R] /Count 1 >>',
        '<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 5 0 R >> >> /Contents 4 0 R >>',
        `<< /Length ${new TextEncoder().encode(content).length} >>\nstream\n${content}endstream`,
        '<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>'
    ]
    let pdf = '%PDF-1.4\n'
    const offsets = [0]
    for (const [index, object] of objects.entries()) {
        offsets.push(new TextEncoder().encode(pdf).length)
        pdf += `${index + 1} 0 obj\n${object}\nendobj\n`
    }
    const xrefOffset = new TextEncoder().encode(pdf).length
    pdf += `xref\n0 ${objects.length + 1}\n0000000000 65535 f \n`
    pdf += offsets.slice(1).map(offset => `${String(offset).padStart(10, '0')} 00000 n \n`).join('')
    pdf += `trailer\n<< /Size ${objects.length + 1} /Root 1 0 R >>\nstartxref\n${xrefOffset}\n%%EOF`
    const bytes = new TextEncoder().encode(pdf)
    return bytes.buffer.slice(bytes.byteOffset, bytes.byteOffset + bytes.byteLength)
}

const pdfFile = (name: string, rows: PdfRow[]) => {
    const file = new File([], name, { type: 'application/pdf' })
    const content = createSearchablePdf(rows)
    Object.defineProperty(file, 'arrayBuffer', { value: async () => content })
    return file
}

const samplePdfFile = async (name: string) => {
    const bytes = await readFile(new URL(`../../../../test-data/pos-samples/${name}`, import.meta.url))
    return new File([new Uint8Array(bytes)], name, { type: 'application/pdf' })
}

describe('POS file reader', () => {
    it('parses semicolon-delimited exports with quoted delimiters and escaped quotes', async () => {
        const file = csvFile(
            'sales.csv',
            'Descrição;Quantidade;Total\r\n"Bolo; de chocolate";2;"12,50"\r\n"Pão ""caseiro""";3;6'
        )

        await expect(readPosFile(file)).resolves.toEqual({
            headers: ['Descrição', 'Quantidade', 'Total'],
            rows: [
                ['Bolo; de chocolate', '2', '12,50'],
                ['Pão "caseiro"', '3', '6']
            ]
        })
    })

    it('recognizes localized headers and comma-delimited files', async () => {
        await expect(readPosFile(csvFile(
            'sales.CSV',
            'Produto,Qty,Amount\nBread,2,4.50\n\n'
        ))).resolves.toEqual({
            headers: ['Produto', 'Qty', 'Amount'],
            rows: [['Bread', '2', '4.50']]
        })
    })

    it('rejects unsupported extensions and CSV reports without expected columns', async () => {
        await expect(readPosFile(csvFile('sales.txt', 'a,b,c')))
            .rejects.toThrow('Formato não suportado')

        await expect(readPosFile(csvFile('sales.csv', 'Cliente;Data\nA;2026-10-03')))
            .rejects.toThrow('Não encontrei cabeçalhos de produto, quantidade e total')
    })

    it.each([
        {
            name: 'caixa-europeia-pesquisavel.pdf',
            headers: ['Artigo', 'Qtd', 'Total venda', 'Data', 'Forma pagamento'],
            rows: [
                ['Pao caseiro', '3', '\u20ac 6,00', '04/10/2026', 'Dinheiro'],
                ['Bolo chocolate', '2', '\u20ac 12,50', '04/10/2026', 'Cartao'],
                ['Total report', '', '\u20ac 18,50', '', '']
            ]
        },
        {
            name: 'exporto-retail-compacto.pdf',
            headers: ['Product', 'Qty', 'Price', 'Date', 'Payment'],
            rows: [
                ['Croissant', '2', '3.50', '2026-10-04', 'Card'],
                ['Coffee', '1', '1.80', '2026-10-04', 'Cash'],
                ['Report total', '', '5.30', '', '']
            ]
        },
        {
            name: 'relatorio-pos-detalhado.pdf',
            headers: ['SKU', 'Units', 'Line Total', 'Sale Date', 'Payment Method'],
            rows: [
                ['BOLO-01', '1.5', '\u20ac 12,75', '04.10.2026', 'MB Way'],
                ['PAO-02', '4', '\u20ac 8,00', '04.10.2026', 'Card'],
                ['Report total', '', '\u20ac 20,75', '', '']
            ]
        }
    ])('reads a searchable PDF export: $name', async ({ name, headers, rows }) => {
        const file = await samplePdfFile(name)

        await expect(readPosFile(file)).resolves.toEqual({
            headers,
            rows
        })
    })

    it('rejects a PDF without a searchable text layer', async () => {
        await expect(readPosFile(pdfFile('pdf-sem-texto-pesquisavel.pdf', [])))
            .rejects.toThrow('PDF não tem texto pesquisável')
    })
})
