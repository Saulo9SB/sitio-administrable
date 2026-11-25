namespace Sitio.Infrastructure.Persistence.Seeds;

public static class CategoriaSeed
{
    public static string UpsertSql()
    {
        return
            "INSERT INTO categoria (id,nombre,slug,orden,activa,mostrar_en_menu,clave_prod_serv_sugerida,unidad_medida_sugerida_id,objeto_impuesto_sugerido,tasa_iva_sugerida,created_at,updated_at,updated_by) VALUES " +
            "(md5('categoria:herramientas')::uuid,'Herramientas','herramientas',1,true,true,'27111600',(SELECT id FROM unidad_medida WHERE clave='PZA'),'02',0.16,now(),now(),'system')," +
            "(md5('categoria:tornilleria')::uuid,'Tornillería','tornilleria',2,true,true,'31161500',(SELECT id FROM unidad_medida WHERE clave='PZA'),'02',0.16,now(),now(),'system')," +
            "(md5('categoria:cables')::uuid,'Cables','cables',3,true,true,'26121500',(SELECT id FROM unidad_medida WHERE clave='MT'),'02',0.16,now(),now(),'system') " +
            "ON CONFLICT (slug) DO UPDATE SET nombre=EXCLUDED.nombre, orden=EXCLUDED.orden, activa=TRUE, mostrar_en_menu=EXCLUDED.mostrar_en_menu, clave_prod_serv_sugerida=EXCLUDED.clave_prod_serv_sugerida, unidad_medida_sugerida_id=EXCLUDED.unidad_medida_sugerida_id, objeto_impuesto_sugerido=EXCLUDED.objeto_impuesto_sugerido, tasa_iva_sugerida=EXCLUDED.tasa_iva_sugerida, updated_at=now(), updated_by='system';";
    }
}
