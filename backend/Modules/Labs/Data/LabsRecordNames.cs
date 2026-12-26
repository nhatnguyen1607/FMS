using Fms.Shared.Infrastructure;
using Npgsql;

namespace Fms.Labs.Data;

internal sealed class LabsRecordNames(NpgsqlDataSource database) : SqlRecordNames(database, new()
{
    ["lab_rooms"] = """
        SELECT id,name || ' (' || code || ')',id FROM lab_rooms
        UNION ALL
        SELECT record_id,(old_value->>'name') || ' (' || (old_value->>'code') || ')',record_id
        FROM audit_logs WHERE action='lab_room.deleted' AND record_type='lab_rooms'
        """,
    ["lab_equipment"] = """
        SELECT id,name || ' (' || code || ')',room_id FROM lab_equipment
        UNION ALL
        SELECT record_id,(old_value->>'name') || ' (' || (old_value->>'code') || ')',(old_value->>'roomId')::uuid
        FROM audit_logs WHERE action='lab_equipment.deleted' AND record_type='lab_equipment'
        """,
    ["lab_bookings"] = """
        SELECT b.id,r.name || ' (' || r.code || '), ' || to_char(b.used_on,'DD/MM/YYYY') || ', tiết ' ||
            b.first_period || '–' || b.last_period,b.id
        FROM lab_bookings b JOIN lab_rooms r ON r.id=b.room_id
        """,
    ["equipment_reports"] = """
        SELECT p.id,e.name || ' (' || e.code || ')',p.id FROM equipment_reports p JOIN lab_equipment e ON e.id=p.equipment_id
        """,
});
