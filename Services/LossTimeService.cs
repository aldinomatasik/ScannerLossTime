using LossTimeComponent.Models;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using System;

namespace LossTimeComponent.Services
{
    public class LossTimeService
    {
        private readonly string? _connectionString;

        public LossTimeService(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection");
        }

        public async Task<(DateTime? TStartLossVal, string? RlossVal)> GetLastSDateAndReasonAsync(string machineCode)
        {
            DateTime? tStartLossVal = null;
            string? rLossVal = null;
            using (SqlConnection connection = new SqlConnection(_connectionString))
            {
                await connection.OpenAsync();
                string getLastSDateSql = @"
                    SELECT TOP 1 SDate FROM OEESN
                    WHERE MachineCode = @MachineCode
                    ORDER BY SDate DESC";
                using (SqlCommand command = new SqlCommand(getLastSDateSql, connection))
                {
                    command.Parameters.AddWithValue("@MachineCode", machineCode);
                    var result = await command.ExecuteScalarAsync();
                    if (result != null && result != DBNull.Value)
                    {
                        tStartLossVal = (DateTime)result;
                    }
                }
            }
            return (tStartLossVal, rLossVal);
        }

        public async Task LogUnassignedLossTimeAsync(string machineCode, DateTime startTime, DateTime endTime, double netDowntimeSeconds)
        {
            if (netDowntimeSeconds <= 0) return;

            string sql = @"
            INSERT INTO AssemblyLossTime (Date, MachineCode, Time, LossTime, EndDateTime, Reason)
            VALUES (@Date, @MachineCode, @Time, @LossTime, @EndDateTime, NULL)";

            using (SqlConnection connection = new SqlConnection(_connectionString))
            {
                await connection.OpenAsync();

                using (SqlCommand command = new SqlCommand(sql, connection))
                {
                    command.Parameters.AddWithValue("@Date", startTime.Date);
                    command.Parameters.AddWithValue("@MachineCode", machineCode);
                    command.Parameters.AddWithValue("@Time", startTime.TimeOfDay);
                    command.Parameters.AddWithValue("@LossTime", (int)netDowntimeSeconds);
                    command.Parameters.AddWithValue("@EndDateTime", endTime);

                    try
                    {
                        await command.ExecuteNonQueryAsync();
                        Console.WriteLine($"LossTime berhasil dicatat untuk {machineCode} | {startTime:HH:mm:ss} - {endTime:HH:mm:ss} | Durasi {(int)(netDowntimeSeconds / 60)} menit");
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"Error inserting loss time: {ex.Message}");
                        Console.WriteLine($"StackTrace: {ex.StackTrace}");
                    }
                }
            }
        }


        // **** PERUBAHAN DIMULAI DI SINI ****

        // Tambahkan parameter opsional 'machineCodeFilter'
        public async Task<List<UnassignedLossEvent>> GetUnassignedLossEventsAsync(string? machineCodeFilter = null)
        {
            var lossEvents = new List<UnassignedLossEvent>();

            string sql = "SELECT ID, MachineCode, Date, Time, LossTime, EndDateTime FROM AssemblyLossTime WHERE Reason IS NULL";

            if (!string.IsNullOrEmpty(machineCodeFilter))
            {
                sql += " AND LTRIM(RTRIM(MachineCode)) = @MachineFilter";
            }

            sql += " ORDER BY Date DESC ";

            using (SqlConnection connection = new SqlConnection(_connectionString))
            {
                await connection.OpenAsync();
                using (SqlCommand command = new SqlCommand(sql, connection))
                {
                    // **** PERUBAHAN PARAMETER ****
                    if (!string.IsNullOrEmpty(machineCodeFilter))
                    {
                        command.Parameters.AddWithValue("@MachineFilter", machineCodeFilter.Trim());

                    }

                    using (SqlDataReader reader = await command.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            // Logika pembacaan data Anda sudah benar
                            DateTime lossDate = reader.GetDateTime(2);
                            TimeSpan lossTime = reader.GetTimeSpan(3);
                            int durationSeconds = reader.GetInt32(4);
                            DateTime fullStartTime = lossDate.Add(lossTime);
                            DateTime fullEndTime;

                            if (reader.IsDBNull(5))
                            {
                                fullEndTime = fullStartTime.AddSeconds(durationSeconds);
                            }
                            else
                            {
                                TimeSpan endStartTime = reader.GetTimeSpan(5);
                                fullEndTime = lossDate.Add(endStartTime);
                            }

                            lossEvents.Add(new UnassignedLossEvent
                            {
                                Id = reader.GetInt32(0),
                                MachineCode = reader.GetString(1),
                                StartTime = fullStartTime,
                                EndDateTime = fullEndTime,
                                DurationSeconds = durationSeconds
                            });
                        }
                    }
                }
            }
            return lossEvents;
        }

        // **** PERUBAHAN BERAKHIR DI SINI ****


        public async Task AssignLossTimeReasonAsync(int lossTimeId, string reason, string detailedReason)
        {
            string sql = "UPDATE AssemblyLossTime SET Reason = @Reason, DetailedReason = @DetailedReason WHERE ID = @LossTimeId";

            using (SqlConnection connection = new SqlConnection(_connectionString))
            {
                await connection.OpenAsync();
                using (SqlCommand command = new SqlCommand(sql, connection))
                {
                    command.Parameters.AddWithValue("@Reason", reason);
                    command.Parameters.AddWithValue("@DetailedReason", string.IsNullOrEmpty(detailedReason) ? DBNull.Value : detailedReason);
                    command.Parameters.AddWithValue("@LossTimeId", lossTimeId);
                    await command.ExecuteNonQueryAsync();
                }
            }
        }

        public async Task DeleteLossTimeAsync(int lossTimeId)
        {
            string sql = "DELETE FROM AssemblyLossTime WHERE ID = @LossTimeId";

            using (SqlConnection connection = new SqlConnection(_connectionString))
            {
                await connection.OpenAsync();
                using (SqlCommand command = new SqlCommand(sql, connection))
                {
                    command.Parameters.AddWithValue("@LossTimeId", lossTimeId);
                    await command.ExecuteNonQueryAsync();
                }
            }
        }

        public async Task SaveLossTimeAsync(string reason, string machineCode, DateTime startTime)
        {
            using (SqlConnection connection = new SqlConnection(_connectionString))
            {
                await connection.OpenAsync();

                TimeSpan lossTimeSpan = DateTime.Now - startTime;
                decimal lossTime = (decimal)lossTimeSpan.TotalSeconds;

                string insertLossTimeSql = @"
                    INSERT INTO AssemblyLossTime (Date, MachineCode, Time, LossTime, Reason)
                    VALUES (@Date, @MachineCode, @Time, @LossTime, @Reason)";

                using (SqlCommand command = new SqlCommand(insertLossTimeSql, connection))
                {
                    command.Parameters.AddWithValue("@Date", DateTime.Now.Date);
                    command.Parameters.AddWithValue("@MachineCode", machineCode);
                    command.Parameters.AddWithValue("@Time", DateTime.Now.TimeOfDay);
                    command.Parameters.AddWithValue("@LossTime", lossTime);
                    command.Parameters.AddWithValue("@Reason", reason);
                    await command.ExecuteNonQueryAsync();
                }
            }
        }
    }
}