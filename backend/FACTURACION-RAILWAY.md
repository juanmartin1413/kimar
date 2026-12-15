# Facturación SAS en Railway

**Producción activa desde al menos el 15/12/2026.** TESOROS MARINOS (SAS), CUIT 30-71971748-5, ya emite facturas libres reales. Preservar la base, la numeración, los CAE, los vínculos, el historial y el volumen de PDF en cada cambio y despliegue.

1. Revisar las migraciones sobre PostgreSQL aislado con datos previos y comprobar el respaldo recuperable de la base y los archivos antes de cambios de esquema. Evitar reinicios de datos y pruebas de emisión en producción.
2. Conservar la conexión, los volúmenes y los secretos del emisor. Consultar [FACTURACION-SAS.md](FACTURACION-SAS.md) para la configuración de certificados.
3. Desplegar el backend antes de la web. La API aplica las migraciones al arrancar. Verificar la consulta y descarga de comprobantes existentes.

El switch cambia solo el ambiente de la SAS. El ambiente guardado en base prevalece sobre ARCA_ENVIRONMENT y se conserva al reiniciar. No modifica solicitudes ya confirmadas ni convierte documentos de prueba en reales.

## Correo de comprobantes

1. En Zoho Mail Admin Console → Usuarios → Agregar, crear `comprobantes@kimarcompany.com.ar` como usuario. En Zoho One, usar el panel de administración de Zoho One. Iniciar sesión en la casilla y abrir **Configuración → Enviar correo como**, editar el remitente y guardar **Comprobantes KIMAR** en el campo de nombre visible. [Alta de usuarios](https://www.zoho.com/mail/help/adminconsole/adding-users.html)
2. En la consola de administración de Zoho Mail, abrir **Grupos → Agregar**. Crear el grupo de distribución `consultas-comprobantes@kimarcompany.com.ar`, seleccionar **Todos / Everyone** para que pueda recibir respuestas de clientes externos y agregar como miembros a `comprobantes@kimarcompany.com.ar` y `administracion@kimarcompany.com.ar`. Desde una dirección externa, escribir al grupo y verificar que ambas casillas reciben el mensaje. [Grupos de distribución de Zoho](https://www.zoho.com/mail/help/adminconsole/creating-groups.html)

   Entrar al correo de **Comprobantes**, abrir el engranaje → **Cuentas de correo**, seleccionar la cuenta principal y buscar **Dirección de respuesta / Reply-To**. Si el ajuste aparece bajo **Enviar correo como**, editar el remitente Comprobantes. Ingresar la dirección del grupo y completar la verificación que envíe Zoho. El cliente podrá usar **Responder**. Los mensajes escritos directamente a Comprobantes seguirán llegando a esa casilla. La API documenta el ajuste a nivel de cuenta. La prueba del paso 5 verifica que Zoho lo aplique también a los mensajes con PDF enviados por Kimar. [Configuración de Reply-To](https://www.zoho.com/mail/help/api/put-update-reply-to-address.html)
3. Desde la cuenta de Comprobantes, crear un **Self Client** en la consola de API de Zoho. En **Generate Code**, autorizar `ZohoMail.messages.CREATE,ZohoMail.accounts.READ`. Antes de que venza el código, canjearlo mediante POST al servidor regional de Accounts en `/oauth/v2/token` con los campos `grant_type=authorization_code`, `code`, `client_id` y `client_secret`. Guardar el `refresh_token`. [Flujo de autorización](https://www.zoho.com/developer/oauth/self-client/authorization-code-flow.html)
4. Cargar los valores en **Variables** del servicio backend de Railway. Usar variables privadas para las credenciales.

   Para obtener el token en Windows, abrir PowerShell localmente. Tener a mano el **Client ID**, el **Client Secret** y un código recién generado. El ejemplo usa el centro de datos `.com`. Si la consola muestra otro, usar el servidor de Accounts de esa región. Al terminar, pegar el token desde el portapapeles en la variable privada de Railway y limpiar el portapapeles.

   ```powershell
   $clientId = Read-Host 'Client ID'
   $clientSecret = Read-Host 'Client Secret' -AsSecureString
   $grantCode = Read-Host 'Código temporal' -AsSecureString
   $token = Invoke-RestMethod -Method Post -Uri 'https://accounts.zoho.com/oauth/v2/token' -Body @{
       grant_type = 'authorization_code'
       client_id = $clientId
       client_secret = [System.Net.NetworkCredential]::new('', $clientSecret).Password
       code = [System.Net.NetworkCredential]::new('', $grantCode).Password
   }
   if (!$token.refresh_token) { throw "Zoho no devolvió el refresh token. Revisá el código, la región y las credenciales. $($token.error)" }
   Set-Clipboard -Value $token.refresh_token
   ```

| Variable | Valor |
| --- | --- |
| `ZohoMail__ClientId`, `ZohoMail__ClientSecret`, `ZohoMail__RefreshToken` | Credenciales del Self Client |
| `ZohoMail__Remitente` | Por defecto, `comprobantes@kimarcompany.com.ar` |
| `ZohoMail__AccountsUrl`, `ZohoMail__MailUrl` | Orígenes HTTPS regionales de Zoho Accounts y Zoho Mail. Para EE. UU. se usan por defecto `https://accounts.zoho.com` y `https://mail.zoho.com` |
| `ZohoMail__Automatico` | Empezar con `false`. Habilitar con `true` después de la prueba |

5. Desplegar primero la API y luego la web. En Facturación, abrir un comprobante de prueba autorizado y solicitar un envío manual a una dirección interna. Verificar remitente, asunto, PDF y resultado en el detalle. Pulsar **Responder** desde el mensaje recibido y comprobar que la respuesta aparece en Comprobantes y Administración.
6. Activar `ZohoMail__Automatico=true` en el backend y aplicar el cambio en Railway. Las facturas de venta autorizadas en producción desde ese momento generan el envío automático. El interruptor controla el alta de nuevos envíos. Los ya programados conservan su historial y su calendario.

La validación anterior con credenciales del dueño no valida a la SAS. Este cambio no realizó emisiones reales ni modificó variables remotas de Railway.
