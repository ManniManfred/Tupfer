<?php
/** @var array $_ */
/** @var \OCP\IL10N $l10n */
$l10n = $_['l10n'];
?>
<div id="tupfer-app" data-editor="<?php p($_['editorUrl']); ?>" data-immich="<?php p($_['immichUrl']); ?>"
	data-immich-proxy="<?php p($_['immichProxy']); ?>">
<?php if ($_['installed']): ?>
	<iframe id="tupfer-frame" title="Tupfer Designer" allow="microphone; fullscreen; autoplay; clipboard-read; clipboard-write"></iframe>
<?php else: ?>
	<div class="tupfer-missing">
		<h2>Tupfer Designer</h2>
		<p><?php print_unescaped($l10n->t('Der Designer fehlt in dieser App (Ordner %1$s). Bitte das fertige Paket %2$s aus den Releases installieren oder die App mit %3$s bauen.',
			['<code>editor/</code>', '<code>Tupfer-Designer-Nextcloud.tar.gz</code>', '<code>nextcloud/build.sh</code>'])); ?></p>
	</div>
<?php endif; ?>
</div>
