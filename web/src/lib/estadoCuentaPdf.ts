import type { Externa } from './deudas'
import { Cliente, Venta } from './types'
import { formatFecha, formatPesoFiscal as formatPeso, today } from './format'
import { brandPdf } from './brandPdf'
import { kimarContact } from './contact'
import { movimientosCuenta, origenCuenta, estadoMovimiento } from './cuentaCorriente'

function direccionCliente(cliente: Cliente): string {
  const partes = [
    [cliente.calle, cliente.altura].filter(Boolean).join(' '),
    cliente.localidad,
    cliente.provincia,
    cliente.codigoPostal,
  ].filter(Boolean)
  return partes.join(' · ')
}

function conceptoVenta(venta: Venta): string {
  if (venta.items.length === 0) return '—'
  const primero = venta.items[0]
  const resto = venta.items.length - 1
  return resto > 0 ? `${primero.descripcion} y ${resto} más` : primero.descripcion
}

export interface EstadoCuenta {
  cliente: Cliente
  ventas: Venta[]
  saldoAFavor?: number
  pendienteRecepcion?: number
  externas?: Externa[]
}

export function prepararEstadoCuenta({ cliente, ventas, saldoAFavor = 0, pendienteRecepcion = 0, externas = [] }: EstadoCuenta) {
  const direccion = direccionCliente(cliente)
  const pendientes = movimientosCuenta(ventas, externas).filter(m => !m.anulada && m.saldo > 0.005)
  const proximoVence = pendientes.map(m => m.vence).filter((f): f is string => !!f).sort()[0]
  const saldoTotal = pendientes.reduce((s, m) => s + m.saldo, 0)
  const filas = pendientes.map(m => {
    const concepto = m.venta ? conceptoVenta(m.venta) :
      m.externa?.datos.items.map(i => i.cantidad + ' ' + i.unidad + ' ' + i.descripcion).join(', ') || 'Deuda'
    const columnas = [
      formatFecha(m.fecha), origenCuenta[m.origen] + '\n' + concepto,
      m.remito || '—', m.factura || '—', formatPeso(m.saldo),
      m.vence ? formatFecha(m.vence) : '—', estadoMovimiento(m),
    ]
    const detalle: string[] = []
    if (m.total - m.saldo > 0.005) {
      detalle.push('Importe original: ' + formatPeso(m.total))
      if (m.credito > 0) detalle.push('Crédito aplicado: -' + formatPeso(m.credito))
      for (const p of m.pagos) {
        detalle.push([p.historico ? 'Pago histórico' : 'Pago', formatFecha(p.fecha), p.formaPago, '-' + formatPeso(p.monto)].filter(Boolean).join(' · '))
      }
      detalle.push('Saldo pendiente: ' + formatPeso(m.saldo))
    }
    return { columnas, detalle }
  })
  return { cliente, direccion, filas, proximoVence, saldoTotal, saldoAFavor, pendienteRecepcion, fecha: today() }
}

function escapar(s: string) {
  return String(s).replaceAll('&', '&amp;').replaceAll('<', '&lt;').replaceAll('>', '&gt;')
}

export function buildEstadoCuentaHTML(estado: EstadoCuenta) {
  const { cliente, direccion, filas, proximoVence, saldoTotal, saldoAFavor, pendienteRecepcion, fecha } = prepararEstadoCuenta(estado)
  const rows = filas.map((fila, i) =>
    `<tr style="background:${i % 2 ? brandPdf.rowAlt : '#fff'}">${fila.columnas.map(s => '<td>' + escapar(s) + '</td>').join('')}</tr>` +
    (fila.detalle.length ? '<tr><td colspan="7" style="text-align:left;color:#334155;font-weight:normal;padding:6px 16px 12px">' + fila.detalle.map(escapar).join('<br>') + '</td></tr>' : '')
  ).join('')
  return `<!DOCTYPE html>
<html lang="es">
<head>
  <meta charset="utf-8">
  <title>Kimar - Estado de Cuenta - ${escapar(cliente.nombre)}</title>
  <style>
    *{margin:0;padding:0;box-sizing:border-box}
    @page{size:A4 portrait;margin:0}
    body{width:210mm;min-height:297mm;background:#fff;-webkit-print-color-adjust:exact;print-color-adjust:exact;display:flex;flex-direction:column}
    table{width:100%;border-collapse:collapse;table-layout:fixed;font:11px ${brandPdf.fontBody}}
    td,th{padding:8px 4px;text-align:center;overflow-wrap:anywhere}
    th{background:${brandPdf.gold};color:${brandPdf.navy};font-size:10px}
    td:nth-child(2),th:nth-child(2){width:26%;text-align:left;white-space:pre-line}
    td:nth-child(5),th:nth-child(5){width:16%;text-align:right;font-weight:bold}
    td:last-child{color:#b91c1c;font-weight:bold}
    tr{break-inside:avoid}
  </style>
</head>
<body>

  <!-- Header -->
  <div style="background:#fff;padding:24px 32px 14px;display:flex;align-items:center;gap:24px">
    <div style="width:64px;height:64px;border-radius:50%;overflow:hidden;flex-shrink:0;border:2px solid ${brandPdf.gold}">
      <img src="/logoLangoBackground.png" style="width:100%;height:100%;object-fit:cover" />
    </div>
    <div style="flex:1">
      <div style="font-size:26px;font-weight:700;letter-spacing:8px;color:${brandPdf.navy};font-family:${brandPdf.fontHeading}">KIMAR</div>
      <div style="font-size:8px;letter-spacing:4px;color:${brandPdf.gold};margin-top:2px;font-family:${brandPdf.fontHeading}">MARISCOS PREMIUM</div>
    </div>
    <div style="text-align:right;font-family:${brandPdf.fontBody}">
      <div style="font-size:16px;font-weight:700;color:${brandPdf.navy};letter-spacing:2px">ESTADO DE CUENTA</div>
      <div style="font-size:11px;color:#666;margin-top:2px">${formatFecha(fecha)}</div>
    </div>
  </div>

  <!-- Navy decorative band -->
  <div style="background:${brandPdf.navy};height:16px;border-radius:0 0 50% 50%/0 0 12px 12px;margin:0 -6px"></div>

  <!-- Cliente -->
  <div style="margin:20px 24px 0;border:1px solid ${brandPdf.light};border-radius:8px;padding:14px 20px;font-family:${brandPdf.fontBody}">
    <div style="font-size:9px;letter-spacing:1px;color:${brandPdf.sea};font-weight:700;margin-bottom:4px">CLIENTE</div>
    <div style="font-size:14px;font-weight:700;color:${brandPdf.navy}">${escapar(cliente.nombre)}</div>
    ${direccion ? `<div style="font-size:11px;color:#555;margin-top:2px">${escapar(direccion)}</div>` : ''}
    <div style="display:flex;gap:24px;margin-top:6px;font-size:11px;color:#555">
      ${cliente.telefono1 ? `<span>Tel: ${escapar(cliente.telefono1)}</span>` : ''}
      ${cliente.cuit ? `<span>CUIT: ${escapar(cliente.cuit)}</span>` : ''}
    </div>
  </div>

  <div style="margin:20px 24px 0;border:1px solid ${brandPdf.light}">
    <table><thead><tr><th>FECHA</th><th>CONCEPTO</th><th>REMITO</th><th>FACTURA</th><th>SALDO</th><th>VENCE</th><th>ESTADO</th></tr></thead>
      <tbody>${rows}</tbody></table>
  </div>

  <!-- Resumen -->
  <div style="margin:20px 24px 0;border:1px solid ${brandPdf.light};border-radius:8px;overflow:hidden;font-family:${brandPdf.fontBody}">
    <div style="background:${brandPdf.navy};color:#fff;font-size:11px;font-weight:700;letter-spacing:1px;padding:8px 16px">RESUMEN DE CUENTA</div>
    <div style="display:flex;justify-content:space-between;padding:8px 16px;font-size:12px;border-bottom:1px solid ${brandPdf.light}">
      <span style="color:#555">Operaciones pendientes</span><span style="font-weight:700;color:${brandPdf.navy}">${filas.length}</span>
    </div>
    <div style="display:flex;justify-content:space-between;padding:8px 16px;font-size:12px;border-bottom:1px solid ${brandPdf.light}">
      <span style="color:#555">Próximo vencimiento</span><span style="font-weight:700;color:#b91c1c">${proximoVence ? formatFecha(proximoVence) : '—'}</span>
    </div>
    <div style="display:flex;justify-content:space-between;padding:8px 16px;font-size:13px">
      <span style="color:#555;font-weight:700">Saldo pendiente</span><span style="font-weight:700;color:#b91c1c">${formatPeso(saldoTotal)}</span>
    </div>
  </div>

  <p style="padding:16px 24px">Saldo a favor disponible: ${formatPeso(saldoAFavor)} · Saldo neto: ${formatPeso(saldoTotal - saldoAFavor)}</p><p style="padding:0 24px">Recepciones pendientes de confirmación (no descontadas): ${formatPeso(pendienteRecepcion)}</p>
  <!-- Spacer -->
  <div style="flex:1"></div>

  <!-- Footer -->
  <div style="margin:24px 24px 0;padding:10px 0;border-top:2px solid ${brandPdf.gold};text-align:center">
    <span style="color:${brandPdf.navy};font-size:9.5px;letter-spacing:2px;font-weight:700;font-family:${brandPdf.fontBody}">KIMAR</span>
    <span style="color:${brandPdf.gold};font-size:9.5px;letter-spacing:2px;font-family:${brandPdf.fontBody}">&nbsp;|&nbsp; EXCELENCIA EN CADA PROCESO</span>
    <div style="font-size:9px;color:${brandPdf.sea};margin-top:8px;font-family:${brandPdf.fontBody}">
      ${kimarContact.telefonoAdmin} (Adm.) &nbsp;·&nbsp; ${kimarContact.emailAdmin}
    </div>
    <div style="font-size:8.5px;color:#999;margin-top:6px;font-family:${brandPdf.fontBody}">
      Este documento refleja el estado de la cuenta corriente al momento de su emisión. Si usted realizó un pago que aún no se encuentra registrado, le solicitamos remitir el comprobante a nuestra Oficina de Administración.
    </div>
  </div>

</body>
</html>`
}

export function verEstadoCuenta(estado: EstadoCuenta) {
  const win = window.open('', '_blank')
  if (!win) throw new Error('Permití las ventanas emergentes para ver el estado de cuenta.')
  win.opener = null
  win.document.write(buildEstadoCuentaHTML(estado))
  win.document.close()
}
