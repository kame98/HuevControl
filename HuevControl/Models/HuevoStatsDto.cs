using System.Collections.Generic;

namespace HuevControl.Models
{
    public class HuevoStatsDto
    {
        public int Total { get; set; }
        public decimal PesoPromedio { get; set; }
        public Dictionary<string, int> PorCategoria { get; set; } = new Dictionary<string, int>();
        public Dictionary<string, int> PorColor { get; set; } = new Dictionary<string, int>();
    }
}
