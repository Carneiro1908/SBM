
export interface PosFileTable {
    headers: string[]
    rows: string[][]
}

const normalize = (value: string) => value
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .toLocaleLowerCase()

const isHeader = (line: string) => {
    const value = normalize(line)
    const hasProduct = /produto|descricao|designacao|artigo|item|product|sku/.test(value)
    const hasQuantity = /quantidade|qtd|qty|quantity|units/.test(value)
    const hasAmount = /total|valor|amount|price|preco|venda/.test(value)
    return hasProduct && hasQuantity && hasAmount
}

const isCashClosingReport = (text: string) => {
    const value = normalize(text)
    return /fecho de caixa|fechamento de caixa|vendas por forma de pagamento|reconciliacao do dinheiro/.test(value)
}

const cashClosingMessage = 'Este ficheiro é um fecho de caixa, com totais por pagamento ou recibo, mas sem artigos e quantidades vendidos. A importação de vendas precisa de uma linha por produto com produto, quantidade e total. Exporte o detalhe de vendas por artigo no POS; não importe os totais do fecho como vendas por produto.'

export async function readPosFile(file: File): Promise<PosFileTable> {
    const extension = file.name.toLocaleLowerCase()
    if (extension.endsWith('.pdf')) {
        return readPdf(await file.arrayBuffer())
    }

    if (extension.endsWith('.csv')) {
        return createTable(parseCsv(await file.text()))
    }
    if (!extension.endsWith('.xlsx')) {
        throw new Error('Formato não suportado. Envie CSV, Excel (.xlsx) ou PDF pesquisável.')
    }

    const { default: readXlsxFile } = await import('read-excel-file/browser')
    const sheets = await readXlsxFile(file)
    let containsCashClosingReport = false
    for (const sheet of sheets) {
        const grid = sheet.data.map(row => row.map(value =>
            value instanceof Date ? value.toISOString().slice(0, 10) : String(value ?? '').trim()))
            .filter(row => row.some(Boolean))
        if (grid.some(row => isHeader(row.join(' ')))) return createTable(grid)
        if (isCashClosingReport(`${sheet.sheet} ${grid.flat().join(' ')}`)) containsCashClosingReport = true
    }
    if (containsCashClosingReport) throw new Error(cashClosingMessage)
    throw new Error('Não encontrei uma folha com cabeçalhos de produto, quantidade e total.')
}

function createTable(grid: string[][]): PosFileTable {
    const headerIndex = grid.findIndex(row => isHeader(row.join(' ')))
    if (headerIndex < 0) {
        if (isCashClosingReport(grid.flat().join(' '))) throw new Error(cashClosingMessage)
        throw new Error('Não encontrei cabeçalhos de produto, quantidade e total. Escolha um relatório detalhado exportado pela caixa, com uma linha por produto vendido.')
    }
    return {
        headers: grid[headerIndex],
        rows: grid.slice(headerIndex + 1).filter(row => row.some(Boolean))
    }
}

function parseCsv(text: string): string[][] {
    const firstLine = text.split(/\r?\n/, 1)[0] || ''
    const delimiter = [';', ',', '\t'].sort((left, right) =>
        firstLine.split(right).length - firstLine.split(left).length)[0]
    const rows: string[][] = []
    let row: string[] = []
    let cell = ''
    let quoted = false

    for (let index = 0; index < text.length; index += 1) {
        const character = text[index]
        if (character === '"' && quoted && text[index + 1] === '"') {
            cell += '"'
            index += 1
        } else if (character === '"') {
            quoted = !quoted
        } else if (character === delimiter && !quoted) {
            row.push(cell.trim())
            cell = ''
        } else if ((character === '\n' || character === '\r') && !quoted) {
            if (character === '\r' && text[index + 1] === '\n') index += 1
            row.push(cell.trim())
            if (row.some(Boolean)) rows.push(row)
            row = []
            cell = ''
        } else {
            cell += character
        }
    }
    row.push(cell.trim())
    if (row.some(Boolean)) rows.push(row)
    return rows
}

interface PdfTextItem {
    text: string
    x: number
}

interface PdfTextLine {
    y: number
    items: PdfTextItem[]
}

async function readPdf(buffer: ArrayBuffer): Promise<PosFileTable> {
    if (!('try' in Promise) || typeof (Promise as any).try !== 'function') {
        (Promise as any).try = function (fn: (...args: any[]) => any, ...args: any[]) {
            return new Promise(resolve => {
                resolve(fn(...args))
            })
        }
    }
    const pdfjs = await import('pdfjs-dist/legacy/build/pdf.mjs')
    pdfjs.GlobalWorkerOptions.workerSrc ||= `${import.meta.env.BASE_URL}pdf.worker.min.js`
    const document = await pdfjs.getDocument({ data: new Uint8Array(buffer) }).promise

    const outputRows: string[][] = []
    let headers: string[] | undefined
    let extractedText = ''

    for (let pageNumber = 1; pageNumber <= document.numPages; pageNumber += 1) {
        const page = await document.getPage(pageNumber)
        const content = await page.getTextContent()
        extractedText += ` ${content.items.map(item => 'str' in item ? item.str : '').join(' ')}`
        const lines: PdfTextLine[] = []

        for (const item of content.items) {
            if (!('str' in item) || !item.str.trim()) continue
            const y = item.transform[5]
            let line = lines.find(candidate => Math.abs(candidate.y - y) < 3)
            if (!line) {
                line = { y, items: [] }
                lines.push(line)
            }
            line.items.push({ text: item.str.trim(), x: item.transform[4] })
        }
        lines.sort((a, b) => b.y - a.y)

        const headerLine = lines.find(line => isHeader(line.items.map(item => item.text).join(' ')))
        if (headerLine) {
            const headerItems = [...headerLine.items].sort((a, b) => a.x - b.x)
            headers = headerItems.map(item => item.text)
            const headerY = headerLine.y
            for (const line of lines.filter(candidate => candidate.y < headerY)) {
                const cells = headerItems.map(() => '')
                for (const item of line.items) {
                    const column = headerItems.reduce((bestIndex, header, index) =>
                        Math.abs(header.x - item.x) < Math.abs(headerItems[bestIndex].x - item.x)
                            ? index
                            : bestIndex, 0)
                    cells[column] = `${cells[column]} ${item.text}`.trim()
                }
                if (cells.some(Boolean)) outputRows.push(cells)
            }
        }
    }

    if (!headers) {
        if (isCashClosingReport(extractedText)) throw new Error(cashClosingMessage)
        throw new Error('O PDF não tem texto pesquisável nem uma tabela identificável de produto, quantidade e total.')
    }
    return { headers, rows: outputRows.filter(row => row.some(Boolean)) }
}
