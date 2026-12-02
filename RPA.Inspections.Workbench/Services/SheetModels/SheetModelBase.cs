using System;
using System.Collections.Generic;
using System.Linq;

namespace RPA.Inspections.Workbench.Services.SheetModels
{
    public class SheetModelBase
    {
        protected ICellWriter cells;

        public SheetModelBase(ICellWriter cells)
        {
            this.cells = cells;
        }

        public virtual void SetCell(string key, object value)
        {
            cells.SetCell(key, value);

        }
    }
}