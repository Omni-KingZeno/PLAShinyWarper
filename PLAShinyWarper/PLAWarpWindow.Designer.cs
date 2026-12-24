#nullable enable
namespace PLAShinyWarper
{
    partial class PLAWarpWindow
    {
        private System.ComponentModel.IContainer? components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                components?.Dispose();
                _bot.Stop();
            }
            base.Dispose(disposing);
        }

        private void InitializeComponent()
        {
            SuspendLayout();
            AutoScaleDimensions = new System.Drawing.SizeF(7F, 15F);
            AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            ClientSize = new System.Drawing.Size(1240, 800);
            MinimumSize = new System.Drawing.Size(1040, 700);
            Name = "PLAWarpWindow";
            StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
            Text = "PLAShinyWarper — PLA 1.1.1 Warper, Live Shiny Radar, Outbreak Permuter & Bot";
            ResumeLayout(false);
        }
    }
}
