<?php
// Copy this file to config.php (same folder) and fill in your database details from GoDaddy cPanel → MySQL Databases.
// config.php is never sent to visitors: PHP runs it, and .htaccess blocks direct access too.
return [
    // GoDaddy shared hosting: the host is usually "localhost".
    'dsn'  => 'mysql:host=localhost;dbname=YOUR_DATABASE_NAME;charset=utf8mb4',
    'user' => 'YOUR_DATABASE_USER',
    'pass' => 'YOUR_DATABASE_PASSWORD',

    // Optional limits (these are the defaults)
    'allow_register'     => true, // set to false to stop new online accounts
    'max_home'           => 60,   // Pokémon per player in the Home box
    'max_open_trades'    => 5,    // open GTS offers per player
    'max_wonder_waiting' => 3,    // Pokémon per player waiting in Wonder Trade
    'rate_per_minute'    => 90,   // requests per minute per visitor
    'register_per_hour'  => 5,    // new accounts per hour per visitor
    'expire_days'        => 30,   // GTS offers older than this are hidden from the list
    'tower_min_seconds'  => 15,   // a Battle Tower win only counts this many seconds after the last one
    'guild_raid_hp'      => 200000, // HP of each guild's weekly raid boss
    'guild_max'          => 30,   // members per guild
    'raid_hp'            => 300000, // HP of the default weekly shared raid boss (everyone's damage adds up)

    // Admin page (admin.php). Leave empty to keep it off. Use a long password, or better a hash made with
    // php -r "echo password_hash('your-password', PASSWORD_DEFAULT);"
    'admin_password'     => '',
];
