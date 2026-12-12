#!/bin/sh
# Tạo chỉ mục roomtypes_idx và guests_idx (idempotent). Xem SDS mục 5.5.
ES=http://elasticsearch:9200
SETTINGS='"settings":{"index":{"number_of_replicas":0},"analysis":{
 "char_filter":{"d_map":{"type":"mapping","mappings":["đ=>d","Đ=>D"]}},
 "filter":{"edge":{"type":"edge_ngram","min_gram":2,"max_gram":15}},
 "analyzer":{
  "vi_fold":{"type":"custom","char_filter":["d_map"],"tokenizer":"standard","filter":["lowercase","asciifolding"]},
  "vi_suggest":{"type":"custom","char_filter":["d_map"],"tokenizer":"standard","filter":["lowercase","asciifolding","edge"]}}}}'

create() {  # $1 = tên chỉ mục, $2 = JSON mappings
  code=$(curl -s -o /dev/null -w '%{http_code}' -I "$ES/$1")
  if [ "$code" = "200" ]; then echo "$1: đã tồn tại, bỏ qua"; return; fi
  curl -sf -X PUT "$ES/$1" -H 'Content-Type: application/json' -d "{$SETTINGS,\"mappings\":$2}" && echo " -> $1: đã tạo"
}

create roomtypes_idx '{"properties":{
 "kind":{"type":"keyword"},"refId":{"type":"keyword"},
 "name":{"type":"text","analyzer":"vi_fold","fields":{"suggest":{"type":"text","analyzer":"vi_suggest","search_analyzer":"vi_fold"}}},
 "description":{"type":"text","analyzer":"vi_fold"},
 "amenities":{"type":"keyword","fields":{"fold":{"type":"text","analyzer":"vi_fold"}}},"pricePerNight":{"type":"long"},"capacity":{"type":"integer"}}}'

create guests_idx '{"properties":{
 "refId":{"type":"keyword"},
 "fullName":{"type":"text","analyzer":"vi_fold","fields":{"suggest":{"type":"text","analyzer":"vi_suggest","search_analyzer":"vi_fold"}}},
 "phone":{"type":"keyword"},"idNumber":{"type":"keyword"},"email":{"type":"keyword"}}}'
