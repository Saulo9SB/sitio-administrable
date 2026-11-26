/** Mensajes en lenguaje claro para los códigos de error (409) de la API. */
export const MENSAJES: Record<string, string> = {
  ultimo_admin:
    'No se puede desactivar: es el último Administrador activo. Activa o crea otro Administrador primero.',
  no_auto_desactivar: 'No puedes desactivar tu propio usuario.',
  email_duplicado: 'Ya existe un usuario con ese correo.',
  rol_protegido: 'El rol Administrador viene de fábrica y no se puede modificar.',
  rol_con_usuarios: 'El rol tiene usuarios; asígnales otro rol antes de eliminarlo.',
  ultimo_metodo_activo:
    'La tienda necesita al menos un método de pago activo: activa otro antes de desactivar este.',
  spei_sin_datos: 'Para activar SPEI captura banco, titular y CLABE y guarda la configuración.',
}

/** Mensaje claro para un código de la API, o el que mandó la API. */
export const mensajeDe = (code: string | undefined, porDefecto: string) =>
  (code && MENSAJES[code]) || porDefecto
