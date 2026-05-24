using System;

namespace HuevControl.Models
{
    public class HuevoDto
    {
        public int Id { get; set; }
        public decimal? Peso { get; set; }
        public string Categoria { get; set; }
        public string Color { get; set; }
        public DateTime FechaIngreso { get; set; }
    }

    public class HuevoCreateDto
    {
        public decimal? Peso { get; set; }
        public string Categoria { get; set; }
        public string Color { get; set; }
    }
}
