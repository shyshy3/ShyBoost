// Shy Boost - layout da janela (XAML carregado em tempo de execução)
// As cores vêm de recursos dinâmicos (DynamicResource), trocados pelo tema escolhido.
namespace OtimizadorJogos
{
    static class Xaml
    {
        public const string Main = @"
<Window xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
        xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
        Title='Shy Boost' Width='1240' Height='800' MinWidth='1000' MinHeight='640'
        WindowStartupLocation='CenterScreen' Background='{DynamicResource BgGrad}'
        FontFamily='Segoe UI Variable Text, Segoe UI' TextOptions.TextFormattingMode='Display'
        UseLayoutRounding='True'>

  <Window.Resources>
    <FontFamily x:Key='Icons'>Segoe Fluent Icons, Segoe MDL2 Assets</FontFamily>
    <Color x:Key='AccentColor'>#A26BFA</Color>
    <LinearGradientBrush x:Key='AccentGrad' StartPoint='0,0' EndPoint='1,1'>
      <GradientStop Color='#7C3AED' Offset='0'/><GradientStop Color='#B26BFF' Offset='1'/>
    </LinearGradientBrush>
    <LinearGradientBrush x:Key='BgGrad' StartPoint='0,0' EndPoint='1,1'>
      <GradientStop Color='#17162A' Offset='0'/><GradientStop Color='#1D1A33' Offset='1'/>
    </LinearGradientBrush>
    <SolidColorBrush x:Key='SideBrush' Color='#B3120F28'/>
    <RadialGradientBrush x:Key='GlowA'><GradientStop Color='#667C3AED' Offset='0'/><GradientStop Color='#007C3AED' Offset='1'/></RadialGradientBrush>
    <RadialGradientBrush x:Key='GlowB'><GradientStop Color='#40B26BFF' Offset='0'/><GradientStop Color='#00B26BFF' Offset='1'/></RadialGradientBrush>
    <LinearGradientBrush x:Key='StreakBrush' StartPoint='0,0' EndPoint='1,0'><GradientStop Color='#00B26BFF' Offset='0'/><GradientStop Color='#55B26BFF' Offset='1'/></LinearGradientBrush>
    <SolidColorBrush x:Key='CardBrush' Color='#211F35'/>
    <SolidColorBrush x:Key='HoverBrush' Color='#28263F'/>
    <SolidColorBrush x:Key='TrackBrush' Color='#2E2B47'/>
    <SolidColorBrush x:Key='GhostBrush' Color='#2B2944'/>
    <SolidColorBrush x:Key='SubBrush' Color='#8E8BA8'/>
    <SolidColorBrush x:Key='MutedBrush' Color='#5F5C7A'/>

    <!-- Botão principal: brilho na cor do tema + leve zoom no hover -->
    <Style x:Key='Btn' TargetType='Button'>
      <Setter Property='Foreground' Value='White'/>
      <Setter Property='Background' Value='{DynamicResource AccentGrad}'/>
      <Setter Property='FontSize' Value='12'/>
      <Setter Property='FontWeight' Value='SemiBold'/>
      <Setter Property='Padding' Value='13,6'/>
      <Setter Property='Cursor' Value='Hand'/>
      <Setter Property='Template'>
        <Setter.Value>
          <ControlTemplate TargetType='Button'>
            <Border x:Name='b' Background='{TemplateBinding Background}' CornerRadius='9' Padding='{TemplateBinding Padding}' RenderTransformOrigin='0.5,0.5'>
              <Border.RenderTransform><ScaleTransform ScaleX='1' ScaleY='1'/></Border.RenderTransform>
              <Border.Effect><DropShadowEffect Color='{DynamicResource AccentColor}' BlurRadius='0' ShadowDepth='0' Opacity='0'/></Border.Effect>
              <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property='IsMouseOver' Value='True'>
                <Trigger.EnterActions>
                  <BeginStoryboard>
                    <Storyboard>
                      <DoubleAnimation Storyboard.TargetName='b' Storyboard.TargetProperty='(UIElement.Effect).(DropShadowEffect.BlurRadius)' To='24' Duration='0:0:0.2'/>
                      <DoubleAnimation Storyboard.TargetName='b' Storyboard.TargetProperty='(UIElement.Effect).(DropShadowEffect.Opacity)' To='0.6' Duration='0:0:0.2'/>
                      <DoubleAnimation Storyboard.TargetName='b' Storyboard.TargetProperty='(UIElement.RenderTransform).(ScaleTransform.ScaleX)' To='1.03' Duration='0:0:0.2'/>
                      <DoubleAnimation Storyboard.TargetName='b' Storyboard.TargetProperty='(UIElement.RenderTransform).(ScaleTransform.ScaleY)' To='1.03' Duration='0:0:0.2'/>
                    </Storyboard>
                  </BeginStoryboard>
                </Trigger.EnterActions>
                <Trigger.ExitActions>
                  <BeginStoryboard>
                    <Storyboard>
                      <DoubleAnimation Storyboard.TargetName='b' Storyboard.TargetProperty='(UIElement.Effect).(DropShadowEffect.BlurRadius)' To='0' Duration='0:0:0.25'/>
                      <DoubleAnimation Storyboard.TargetName='b' Storyboard.TargetProperty='(UIElement.Effect).(DropShadowEffect.Opacity)' To='0' Duration='0:0:0.25'/>
                      <DoubleAnimation Storyboard.TargetName='b' Storyboard.TargetProperty='(UIElement.RenderTransform).(ScaleTransform.ScaleX)' To='1' Duration='0:0:0.25'/>
                      <DoubleAnimation Storyboard.TargetName='b' Storyboard.TargetProperty='(UIElement.RenderTransform).(ScaleTransform.ScaleY)' To='1' Duration='0:0:0.25'/>
                    </Storyboard>
                  </BeginStoryboard>
                </Trigger.ExitActions>
              </Trigger>
              <Trigger Property='IsPressed' Value='True'><Setter TargetName='b' Property='Opacity' Value='0.8'/></Trigger>
              <Trigger Property='IsEnabled' Value='False'><Setter TargetName='b' Property='Opacity' Value='0.4'/></Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>
    <Style x:Key='BtnGhost' TargetType='Button' BasedOn='{StaticResource Btn}'>
      <Setter Property='Background' Value='{DynamicResource GhostBrush}'/>
      <Setter Property='Foreground' Value='#E4E2F0'/>
    </Style>

    <!-- Interruptor com a bolinha deslizando -->
    <Style x:Key='Toggle' TargetType='CheckBox'>
      <Setter Property='Cursor' Value='Hand'/>
      <Setter Property='Template'>
        <Setter.Value>
          <ControlTemplate TargetType='CheckBox'>
            <Grid Width='40' Height='22' Background='Transparent'>
              <Border x:Name='track' CornerRadius='11' Background='{DynamicResource TrackBrush}'/>
              <Border x:Name='on' CornerRadius='11' Background='{DynamicResource AccentGrad}' Opacity='0'>
                <Border.Effect><DropShadowEffect Color='{DynamicResource AccentColor}' BlurRadius='14' ShadowDepth='0' Opacity='0.45'/></Border.Effect>
              </Border>
              <Ellipse x:Name='knob' Width='16' Height='16' Fill='White' HorizontalAlignment='Left' Margin='3,0,0,0' Opacity='0.75'>
                <Ellipse.RenderTransform><TranslateTransform X='0'/></Ellipse.RenderTransform>
              </Ellipse>
            </Grid>
            <ControlTemplate.Triggers>
              <Trigger Property='IsChecked' Value='True'>
                <Trigger.EnterActions>
                  <BeginStoryboard>
                    <Storyboard>
                      <DoubleAnimation Storyboard.TargetName='knob' Storyboard.TargetProperty='(UIElement.RenderTransform).(TranslateTransform.X)' To='18' Duration='0:0:0.22'>
                        <DoubleAnimation.EasingFunction><CubicEase EasingMode='EaseOut'/></DoubleAnimation.EasingFunction>
                      </DoubleAnimation>
                      <DoubleAnimation Storyboard.TargetName='on' Storyboard.TargetProperty='Opacity' To='1' Duration='0:0:0.22'/>
                      <DoubleAnimation Storyboard.TargetName='knob' Storyboard.TargetProperty='Opacity' To='1' Duration='0:0:0.22'/>
                    </Storyboard>
                  </BeginStoryboard>
                </Trigger.EnterActions>
                <Trigger.ExitActions>
                  <BeginStoryboard>
                    <Storyboard>
                      <DoubleAnimation Storyboard.TargetName='knob' Storyboard.TargetProperty='(UIElement.RenderTransform).(TranslateTransform.X)' To='0' Duration='0:0:0.22'>
                        <DoubleAnimation.EasingFunction><CubicEase EasingMode='EaseOut'/></DoubleAnimation.EasingFunction>
                      </DoubleAnimation>
                      <DoubleAnimation Storyboard.TargetName='on' Storyboard.TargetProperty='Opacity' To='0' Duration='0:0:0.22'/>
                      <DoubleAnimation Storyboard.TargetName='knob' Storyboard.TargetProperty='Opacity' To='0.75' Duration='0:0:0.22'/>
                    </Storyboard>
                  </BeginStoryboard>
                </Trigger.ExitActions>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>

    <Style x:Key='Check' TargetType='CheckBox'>
      <Setter Property='Foreground' Value='#E4E2F0'/>
      <Setter Property='FontSize' Value='12.5'/>
      <Setter Property='Cursor' Value='Hand'/>
      <Setter Property='Margin' Value='0,0,18,8'/>
      <Setter Property='Template'>
        <Setter.Value>
          <ControlTemplate TargetType='CheckBox'>
            <StackPanel Orientation='Horizontal' Background='Transparent'>
              <Grid Width='18' Height='18'>
                <Border CornerRadius='6' BorderBrush='{DynamicResource MutedBrush}' BorderThickness='1.5'/>
                <Border x:Name='box' CornerRadius='6' Background='{DynamicResource AccentGrad}' Opacity='0'>
                  <TextBlock Text='&#xE73E;' FontFamily='{StaticResource Icons}' Foreground='White' FontSize='11' HorizontalAlignment='Center' VerticalAlignment='Center'/>
                </Border>
              </Grid>
              <ContentPresenter Margin='10,0,0,0' VerticalAlignment='Center'/>
            </StackPanel>
            <ControlTemplate.Triggers>
              <Trigger Property='IsChecked' Value='True'>
                <Trigger.EnterActions><BeginStoryboard><Storyboard>
                  <DoubleAnimation Storyboard.TargetName='box' Storyboard.TargetProperty='Opacity' To='1' Duration='0:0:0.15'/>
                </Storyboard></BeginStoryboard></Trigger.EnterActions>
                <Trigger.ExitActions><BeginStoryboard><Storyboard>
                  <DoubleAnimation Storyboard.TargetName='box' Storyboard.TargetProperty='Opacity' To='0' Duration='0:0:0.15'/>
                </Storyboard></BeginStoryboard></Trigger.ExitActions>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>

    <!-- Item do menu: desliza no hover, ativo em degradê com brilho -->
    <Style x:Key='Nav' TargetType='RadioButton'>
      <Setter Property='Foreground' Value='{DynamicResource SubBrush}'/>
      <Setter Property='FontSize' Value='13'/>
      <Setter Property='Cursor' Value='Hand'/>
      <Setter Property='Margin' Value='0,2'/>
      <Setter Property='Template'>
        <Setter.Value>
          <ControlTemplate TargetType='RadioButton'>
            <Grid>
              <Border x:Name='hover' CornerRadius='11' Background='{DynamicResource CardBrush}' Opacity='0'/>
              <Border x:Name='active' CornerRadius='11' Background='{DynamicResource AccentGrad}' Opacity='0'>
                <Border.Effect><DropShadowEffect Color='{DynamicResource AccentColor}' BlurRadius='18' ShadowDepth='0' Opacity='0.5'/></Border.Effect>
              </Border>
              <StackPanel x:Name='row' Orientation='Horizontal' Margin='12,8'>
                <StackPanel.RenderTransform><TranslateTransform X='0'/></StackPanel.RenderTransform>
                <TextBlock Text='{TemplateBinding Tag}' FontFamily='{StaticResource Icons}' FontSize='14' Width='20'
                           VerticalAlignment='Center' Foreground='{TemplateBinding Foreground}'/>
                <ContentPresenter Margin='10,0,0,0' VerticalAlignment='Center'/>
              </StackPanel>
            </Grid>
            <ControlTemplate.Triggers>
              <Trigger Property='IsMouseOver' Value='True'>
                <Setter Property='Foreground' Value='#F1F0F7'/>
                <Trigger.EnterActions><BeginStoryboard><Storyboard>
                  <DoubleAnimation Storyboard.TargetName='hover' Storyboard.TargetProperty='Opacity' To='1' Duration='0:0:0.15'/>
                  <DoubleAnimation Storyboard.TargetName='row' Storyboard.TargetProperty='(UIElement.RenderTransform).(TranslateTransform.X)' To='4' Duration='0:0:0.15'/>
                </Storyboard></BeginStoryboard></Trigger.EnterActions>
                <Trigger.ExitActions><BeginStoryboard><Storyboard>
                  <DoubleAnimation Storyboard.TargetName='hover' Storyboard.TargetProperty='Opacity' To='0' Duration='0:0:0.2'/>
                  <DoubleAnimation Storyboard.TargetName='row' Storyboard.TargetProperty='(UIElement.RenderTransform).(TranslateTransform.X)' To='0' Duration='0:0:0.2'/>
                </Storyboard></BeginStoryboard></Trigger.ExitActions>
              </Trigger>
              <Trigger Property='IsChecked' Value='True'>
                <Setter Property='Foreground' Value='White'/>
                <Setter Property='FontWeight' Value='SemiBold'/>
                <Trigger.EnterActions><BeginStoryboard><Storyboard>
                  <DoubleAnimation Storyboard.TargetName='active' Storyboard.TargetProperty='Opacity' To='1' Duration='0:0:0.2'/>
                </Storyboard></BeginStoryboard></Trigger.EnterActions>
                <Trigger.ExitActions><BeginStoryboard><Storyboard>
                  <DoubleAnimation Storyboard.TargetName='active' Storyboard.TargetProperty='Opacity' To='0' Duration='0:0:0.2'/>
                </Storyboard></BeginStoryboard></Trigger.ExitActions>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>

    <Style TargetType='ScrollBar'>
      <Setter Property='Width' Value='6'/>
      <Setter Property='Template'>
        <Setter.Value>
          <ControlTemplate TargetType='ScrollBar'>
            <Track x:Name='PART_Track' IsDirectionReversed='True'>
              <Track.Thumb>
                <Thumb>
                  <Thumb.Template>
                    <ControlTemplate TargetType='Thumb'>
                      <Border CornerRadius='3' Background='{DynamicResource TrackBrush}'/>
                    </ControlTemplate>
                  </Thumb.Template>
                </Thumb>
              </Track.Thumb>
            </Track>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>

    <Style TargetType='ToolTip'>
      <Setter Property='Background' Value='{DynamicResource CardBrush}'/>
      <Setter Property='Foreground' Value='#F1F0F7'/>
      <Setter Property='BorderThickness' Value='0'/>
      <Setter Property='Padding' Value='10,6'/>
    </Style>
  </Window.Resources>

  <Grid>
    <Grid.ColumnDefinitions>
      <ColumnDefinition Width='214'/>
      <ColumnDefinition Width='*'/>
    </Grid.ColumnDefinitions>

    <!-- Fundo: brilhos e riscos de luz -->
    <Canvas Grid.ColumnSpan='2' IsHitTestVisible='False' ClipToBounds='True'>
      <Ellipse Width='760' Height='620' Canvas.Left='520' Canvas.Top='-260' Fill='{DynamicResource GlowA}'/>
      <Ellipse Width='620' Height='520' Canvas.Left='-220' Canvas.Top='420' Fill='{DynamicResource GlowB}'/>
      <Ellipse Width='420' Height='380' Canvas.Left='880' Canvas.Top='480' Fill='{DynamicResource GlowB}' Opacity='0.7'/>
      <Rectangle Width='520' Height='2' Canvas.Left='-60' Canvas.Top='160' Fill='{DynamicResource StreakBrush}' Opacity='0.5'>
        <Rectangle.RenderTransform><RotateTransform Angle='-32'/></Rectangle.RenderTransform>
      </Rectangle>
      <Rectangle Width='700' Height='2' Canvas.Left='700' Canvas.Top='760' Fill='{DynamicResource StreakBrush}' Opacity='0.45'>
        <Rectangle.RenderTransform><RotateTransform Angle='-32'/></Rectangle.RenderTransform>
      </Rectangle>
      <Rectangle Width='380' Height='1' Canvas.Left='760' Canvas.Top='520' Fill='{DynamicResource StreakBrush}' Opacity='0.35'>
        <Rectangle.RenderTransform><RotateTransform Angle='-32'/></Rectangle.RenderTransform>
      </Rectangle>
    </Canvas>

    <!-- Menu lateral -->
    <Border x:Name='SideHost' Background='{DynamicResource SideBrush}' BorderBrush='#14FFFFFF' BorderThickness='0,0,1,0'>
      <DockPanel Margin='14,20,14,14'>
        <StackPanel DockPanel.Dock='Top' Orientation='Horizontal' Margin='4,0,0,26'>
          <ContentControl x:Name='LogoHost' Margin='0,0,10,0' VerticalAlignment='Center'/>
          <ContentControl x:Name='WordHost' VerticalAlignment='Center'/>
        </StackPanel>

        <StackPanel DockPanel.Dock='Bottom'>
          <Border Background='{DynamicResource CardBrush}' BorderBrush='#22FFFFFF' BorderThickness='1' CornerRadius='13' Padding='10,9' Cursor='Hand' x:Name='ModoChip'>
            <StackPanel Orientation='Horizontal'>
              <Border Width='30' Height='30' CornerRadius='9' x:Name='ModoChipIcon' Background='{DynamicResource TrackBrush}'>
                <TextBlock Text='&#xE7FC;' FontFamily='{StaticResource Icons}' FontSize='14' Foreground='White'
                           HorizontalAlignment='Center' VerticalAlignment='Center'/>
              </Border>
              <StackPanel Margin='10,0,0,0' VerticalAlignment='Center'>
                <TextBlock Text='Modo Jogo' FontSize='12' FontWeight='SemiBold' Foreground='White'/>
                <TextBlock x:Name='ModoChipText' Text='Desligado' FontSize='11' Foreground='{DynamicResource SubBrush}'/>
              </StackPanel>
            </StackPanel>
          </Border>
          <TextBlock x:Name='VersionText' FontSize='10.5' Foreground='{DynamicResource MutedBrush}' Margin='6,10,0,0'/>
        </StackPanel>

        <StackPanel>
          <RadioButton x:Name='NavVisao'      Style='{StaticResource Nav}' GroupName='nav' Tag='&#xE80F;' Content='Início'/>
          <RadioButton x:Name='NavInputLag'   Style='{StaticResource Nav}' GroupName='nav' Tag='&#xEC4A;' Content='Input Lag'/>
          <RadioButton x:Name='NavWindows'    Style='{StaticResource Nav}' GroupName='nav' Tag='&#xE770;' Content='Windows'/>
          <RadioButton x:Name='NavServicos'   Style='{StaticResource Nav}' GroupName='nav' Tag='&#xE912;' Content='Serviços e apps'/>
          <RadioButton x:Name='NavJogos'      Style='{StaticResource Nav}' GroupName='nav' Tag='&#xE7FC;' Content='Jogos'/>
          <RadioButton x:Name='NavRede'       Style='{StaticResource Nav}' GroupName='nav' Tag='&#xE968;' Content='Rede'/>
          <RadioButton x:Name='NavDrivers'    Style='{StaticResource Nav}' GroupName='nav' Tag='&#xE964;' Content='Drivers'/>
          <RadioButton x:Name='NavLimpeza'    Style='{StaticResource Nav}' GroupName='nav' Tag='&#xE74D;' Content='Limpeza'/>
          <RadioButton x:Name='NavMonitor'    Style='{StaticResource Nav}' GroupName='nav' Tag='&#xE9D2;' Content='Monitoramento'/>
          <RadioButton x:Name='NavConfig'     Style='{StaticResource Nav}' GroupName='nav' Tag='&#xE713;' Content='Configurações'/>
        </StackPanel>
      </DockPanel>
    </Border>

    <!-- Conteúdo -->
    <Grid x:Name='MainHost' Grid.Column='1'>
      <Grid.RowDefinitions>
        <RowDefinition Height='Auto'/>
        <RowDefinition Height='*'/>
        <RowDefinition Height='Auto'/>
      </Grid.RowDefinitions>

      <Grid Margin='30,20,30,14'>
        <Grid.ColumnDefinitions>
          <ColumnDefinition Width='*'/>
          <ColumnDefinition Width='Auto'/>
        </Grid.ColumnDefinitions>
        <StackPanel>
          <TextBlock x:Name='PageTitle' FontSize='22' FontWeight='Bold' Foreground='White' FontFamily='Segoe UI Variable Display, Segoe UI'/>
          <TextBlock x:Name='PageSub' FontSize='12' Foreground='{DynamicResource SubBrush}' Margin='0,4,0,0' TextWrapping='Wrap' MaxWidth='720' HorizontalAlignment='Left'/>
        </StackPanel>
        <StackPanel Grid.Column='1' Orientation='Horizontal' VerticalAlignment='Top'>
          <Button x:Name='BtnUpdate' Style='{StaticResource Btn}' Visibility='Collapsed' Margin='0,0,8,0' ToolTip='Baixar e instalar a versão nova'>
            <StackPanel Orientation='Horizontal'>
              <TextBlock Text='&#xE896;' FontFamily='{StaticResource Icons}' FontSize='12' VerticalAlignment='Center' Margin='0,0,7,0'/>
              <TextBlock x:Name='BtnUpdateText' Text='Atualizar' VerticalAlignment='Center'/>
            </StackPanel>
          </Button>
          <Button x:Name='BtnTheme' Style='{StaticResource BtnGhost}' ToolTip='Trocar o tema de cores' Padding='9,6' Margin='0,0,8,0'>
            <TextBlock Text='&#xE790;' FontFamily='{StaticResource Icons}' FontSize='13'/>
          </Button>
          <Button x:Name='BtnLog' Style='{StaticResource BtnGhost}' ToolTip='Histórico de mudanças' Padding='9,6' Margin='0,0,8,0'>
            <TextBlock Text='&#xE81C;' FontFamily='{StaticResource Icons}' FontSize='13'/>
          </Button>
          <Button x:Name='BtnRestore' Style='{StaticResource Btn}' ToolTip='Cria um ponto para voltar o Windows como está agora'>
            <StackPanel Orientation='Horizontal'>
              <TextBlock Text='&#xE777;' FontFamily='{StaticResource Icons}' FontSize='12' VerticalAlignment='Center' Margin='0,0,8,0'/>
              <TextBlock Text='Ponto de restauração' VerticalAlignment='Center'/>
            </StackPanel>
          </Button>
        </StackPanel>
      </Grid>

      <ScrollViewer x:Name='Scroll' Grid.Row='1' VerticalScrollBarVisibility='Auto' Padding='30,0,26,18'>
        <StackPanel x:Name='PageContent'/>
      </ScrollViewer>

      <Border Grid.Row='2' Padding='30,8,30,10'>
        <DockPanel>
          <TextBlock x:Name='Credit' DockPanel.Dock='Right' FontSize='11.5' Foreground='{DynamicResource MutedBrush}' Text='Shy Boost'/>
          <StackPanel Orientation='Horizontal'>
            <Ellipse x:Name='StatusDot' Width='7' Height='7' Fill='{DynamicResource MutedBrush}' VerticalAlignment='Center' Margin='0,0,10,0'/>
            <TextBlock x:Name='StatusText' Foreground='{DynamicResource SubBrush}' FontSize='12' Text='Pronto. Nada foi alterado.' TextTrimming='CharacterEllipsis'/>
          </StackPanel>
        </DockPanel>
      </Border>
    </Grid>

    <!-- Janelas de aviso do próprio app -->
    <Border x:Name='Overlay' Grid.ColumnSpan='2' Visibility='Collapsed' Background='#A6080614'/>
  </Grid>
</Window>";
    }
}
