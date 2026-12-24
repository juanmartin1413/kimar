import type { Externa } from './deudas'
import { Cliente, Venta } from './types'
import { formatFecha, formatPesoFiscal as formatPeso, today } from './format'
import { brandPdf } from './brandPdf'
import { kimarContact } from './contact'
import { movimientosCuenta } from './cuentaCorriente'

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
    const referencia = [
      m.remito && 'Remito ' + m.remito, m.factura && 'Factura ' + m.factura,
    ].filter(Boolean).join(' · ') || 'Operación'
    const pagos = m.pagos.map(p => ({
      texto: ['Pago imputado', formatFecha(p.fecha), p.formaPago && p.formaPago[0].toUpperCase() + p.formaPago.slice(1)]
        .filter(Boolean).join('     '),
      importe: '- ' + formatPeso(p.monto),
    }))
    if (m.credito > 0) pagos.unshift({ texto: 'Crédito aplicado', importe: '- ' + formatPeso(m.credito) })
    return {
      fecha: formatFecha(m.fecha), referencia, concepto, vence: m.vence ? formatFecha(m.vence) : '—',
      original: formatPeso(m.total), saldo: formatPeso(m.saldo), pagos,
      estado: pagos.length ? 'Pago parcial' : 'Pendiente',
    }
  })
  return { cliente, direccion, filas, proximoVence, saldoTotal, saldoAFavor, pendienteRecepcion, fecha: today() }
}

function escapar(s: string) {
  return String(s).replaceAll('&', '&amp;').replaceAll('<', '&lt;').replaceAll('>', '&gt;')
}

export function buildEstadoCuentaHTML(estado: EstadoCuenta) {
  const { cliente, direccion, filas, proximoVence, saldoTotal, saldoAFavor, pendienteRecepcion, fecha } = prepararEstadoCuenta(estado)
  const rows = filas.map(f => `
    <section class="row ${f.pagos.length ? 'partial' : ''}">
      <div class="grid">
        <span>${f.fecha}</span><b>${escapar(f.referencia)}</b><span>${f.vence}</span>
        <span>${f.original}</span><strong>${f.saldo}</strong>
      </div>
      <div class="desc"><span>${escapar(f.concepto)}</span><b>${f.estado}</b></div>
      ${f.pagos.map(p => `<div class="pay"><span>${escapar(p.texto)}</span><b>${p.importe}</b></div>`).join('')}
    </section>`).join('')
  return `<!DOCTYPE html>
<html lang="es">
<head>
  <meta charset="utf-8">
  <title>Kimar - Estado de Cuenta - ${escapar(cliente.nombre)}</title>
  <style>
    *{margin:0;padding:0;box-sizing:border-box}
    @page{size:A4 portrait;margin:9mm}
    body{width:210mm;padding:9mm;color:${brandPdf.navy};font:12px ${brandPdf.fontBody};font-variant-numeric:tabular-nums;print-color-adjust:exact;-webkit-print-color-adjust:exact}
    @media print{body{width:auto;padding:0}}
    header,.brand,.desc,.pay,.totals,.extra{display:flex;justify-content:space-between;align-items:center}
    header{padding-bottom:15px;border-bottom:3px solid ${brandPdf.navy}}
    .brand{gap:12px}img{width:51px;height:51px;border-radius:50%}
    h1{font:bold 24px ${brandPdf.fontHeading};letter-spacing:5px}
    small{font-size:9px;font-weight:bold;letter-spacing:1.2px;text-transform:uppercase;color:#526b6a}
    h2{font-size:19px;margin-bottom:5px}.right{text-align:right}
    .client{margin:22px 0;line-height:1.5;color:#475b5d}
    .client b{display:block;font-size:16px;color:${brandPdf.navy}}
    .grid{display:grid;grid-template-columns:12% 38% 13% 18% 19%;align-items:baseline;overflow-wrap:anywhere}
    .grid>*:nth-child(n+4){text-align:right}.grid>b{padding-right:8px}
    .head{background:${brandPdf.navy};color:white;padding:11px 12px;font-weight:bold;font-size:10px;letter-spacing:.45px;border-bottom:3px solid ${brandPdf.gold}}
    .row{padding:14px 12px;border-bottom:1px solid #d6dfdd;break-inside:avoid;line-height:16px}
    .grid strong{font-size:14px}.desc{margin:5px 0 0 12%;color:#475b5d;font-size:11.5px;align-items:start}
    .desc span{width:74%;overflow-wrap:anywhere}.desc b{font-size:10px}
    .partial{background:${brandPdf.rowAlt};border-left:3px solid ${brandPdf.gold};padding-left:9px}
    .partial .desc b{color:#8c590c}
    .pay{margin:9px 19% 0 12%;padding:7px 0 0 21px;border-top:1px solid #e2dece;position:relative;color:#17644e;break-inside:avoid}
    .pay span{white-space:pre-wrap}.pay b{white-space:nowrap}
    .pay:before{content:"";position:absolute;top:0;left:3px;width:10px;height:15px;border:solid #739588;border-width:0 0 1.5px 1.5px;border-radius:0 0 0 4px}
    .pay+.pay{margin-top:3px;border:0}
    .summary{margin-top:20px;break-inside:avoid;border-top:2px solid ${brandPdf.navy}}
    .totals{background:#f0f5f4;padding:15px 13px}.totals b{display:block;font-size:14px;margin-top:5px}
    .totals .right b{font-size:20px}.extra{padding:6px 13px;border-bottom:1px solid #d6dfdd}
  </style>
</head>
<body>
  <header>
    <div class="brand"><img alt="" src="/logoLangoBackground.png"><div><h1>KIMAR</h1><small>Mariscos premium</small></div></div>
    <div class="right"><h2>Estado de cuenta</h2><small>${formatFecha(fecha)}</small></div>
  </header>
  <div class="client">
    <b>${escapar(cliente.nombre)}</b>
    ${direccion ? '<div>' + escapar(direccion) + '</div>' : ''}
    ${[cliente.telefono1 && 'Tel. ' + cliente.telefono1, cliente.cuit && 'CUIT ' + cliente.cuit].filter((s): s is string => !!s).map(escapar).join(' · ')}
  </div>
  <div class="grid head"><span>FECHA</span><span>OPERACIÓN</span><span>VENCE</span><span>IMPORTE ORIGINAL</span><span>SALDO PENDIENTE</span></div>
  ${rows}
  <div class="summary">
    <div class="totals">
      <div><small>Operaciones pendientes</small><b>${filas.length}</b></div>
      <div><small>Próximo vencimiento</small><b>${proximoVence ? formatFecha(proximoVence) : '—'}</b></div>
      <div class="right"><small>Saldo neto</small><b>${formatPeso(saldoTotal - saldoAFavor)}</b></div>
    </div>
    <div class="extra"><span>Saldo pendiente</span><b>${formatPeso(saldoTotal)}</b></div>
    <div class="extra"><span>Saldo a favor disponible</span><b>${formatPeso(saldoAFavor)}</b></div>
    <div class="extra"><span>Recepciones pendientes de confirmación (no descontadas)</span><b>${formatPeso(pendienteRecepcion)}</b></div>
  </div>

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
