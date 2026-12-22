namespace FrostShot;

static class Pulso
{
    public static void Ate(Rectangle area, Func<bool> terminou, int limiteMs)
    {
        var t = new Thread(() =>
        {
            var m = Screen.FromRectangle(area).Bounds;
            using var j = new JanelaSemFoco(new Rectangle(m.Right - 2, m.Bottom - 2, 2, 2), true);
            j.Show();
            long fim = Environment.TickCount64 + limiteMs;
            for (int i = 0; !terminou() && Environment.TickCount64 < fim; i++)
            {
                j.BackColor = i % 2 == 0 ? Color.Black : Color.DimGray;
                j.Refresh();
                Application.DoEvents();
                Thread.Sleep(15);
            }
        });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();
    }
}
